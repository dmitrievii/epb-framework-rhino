using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
#if !GRASSHOPPER_STUBS
using System.Drawing;
using System.Windows.Forms;
using Grasshopper.GUI;
using Grasshopper.GUI.Canvas;
using Grasshopper.Kernel.Attributes;
using GH_IO.Serialization;
#endif
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Runtime;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>Opt-in capture settings for the alpha40 hourly validation instrumentation.</summary>
public sealed class EawHourlyTraceSettingsComponent : GH_Component
{
    public EawHourlyTraceSettingsComponent():base("Validation Trace Settings","Trace Settings","Configure opt-in validation instrumentation for ISO 52016 hourly, native MONTHLY and ISO 13790 legacy calculation methods. Leave disconnected from Calculate for the normal low-memory path.","EAW","08 Validation") { }
    public override Guid ComponentGuid=>new("7d240f68-d195-4ae7-8d06-73669a559bb7");

    // V3.1: embedded, clickable editor. The seven original inputs retain their slots and
    // remain authoritative until the user explicitly enables the canvas editor.
    private bool _canvasActive;
    private readonly HashSet<string> _canvasCategories = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _canvasZones = new(StringComparer.Ordinal);
    private bool _canvasZonesOverride;
    private EawHourlyTraceStorageMode _canvasStorage=EawHourlyTraceStorageMode.StreamToDisk;
    private (string Id,string Label)[] _availableZones=Array.Empty<(string,string)>();

    private static readonly (string Category,string Title,string Preview)[] SignalGroups =
    {
        ("ventilation","Ventilation / heat recovery","14 signals: actual & scheduled m3/s, supply/return air, HR, bypass, heat flow"),
        ("thermal","Air / operative / MRT temperatures","4 zone temperature signals"),
        ("load","Heating / cooling demand","7 signed / heating / cooling / capacity signals"),
        ("setpoint","Temperature setpoints","Heating and cooling setpoints"),
        ("schedule","Operation & occupancy","Occupancy, lighting, ventilation runtime factors"),
        ("gains","People / equipment / CO2 generation","9 gains signals; CO2 production is NOT zone concentration"),
        ("lighting","Daylight lighting controls","4 resolved / baseline / glazing signals"),
        ("control","Dynamic facade / shading","18 control-state signals; per-device records may be large"),
        ("surface","Surface temperatures / solar","Surface-level records; can be very large"),
        ("node","Thermal node temperatures","One signal per thermal node; large data"),
        ("balance","Hourly thermal energy balance","9 thermal-balance signals"),
        ("climate","Outdoor weather and sun","7 climate signals (recorded per selected zone)"),
        ("avf","Actively ventilated facade","10 facade signals when executed"),
        ("solver","Solver convergence","4 numerical diagnostics signals"),
        ("time","Time & chronology","5 time/phase signals"),
        ("monthly","Monthly thermal metrics","Monthly route only"),
        ("monthly_physics","Monthly physical results","Monthly route only"),
    };
    // Verified quantity identifiers emitted by Iso52016HourlyMaterializer.RecordTraceHour.
    // A requested signal is not guaranteed to be present: the corresponding subsystem
    // must execute and Calculate must record its actual value.
    private static readonly IReadOnlyDictionary<string,string[]> SignalDetails=
        new Dictionary<string,string[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["avf"] = new[]{"airflow_m3s","auxiliary_electric_w","cavity_air_c","cavity_velocity_ms","main_function","mode","physics_provider","pressure_difference_pa","table34_rule","zone_heat_w"},
        ["balance"] = new[]{"avf_w","hvac_w","internal_convective_w","residual_w","solar_convective_w","storage_w","surface_convection_w","thermal_bridges_w","ventilation_w"},
        ["climate"] = new[]{"dhi_wm2","dni_wm2","ghi_wm2","outdoor_air_c","relative_humidity_fraction","solar_altitude_deg","solar_azimuth_deg"},
        ["control"] = new[]{"current_g","current_tau_solar","current_tau_v","current_u_wm2k","day","daylight","decision_id","glare","hc","hflow","occ","physical_state_id","rad","reference_state","selection_rule","state_extension","state_number","tint"},
        ["gains"] = new[]{"co2_production_lh","equipment_w","internal_base_w","internal_resolved_w","lighting_base_w","lighting_resolved_w","moisture_production_gh","people_w","process_electric_w"},
        ["lighting"] = new[]{"adjusted","baseline_factor","current_tau_v","resolved_factor"},
        ["load"] = new[]{"capacity_clipping_active","cooling_w","heating_w","maximum_cooling_w","maximum_heating_w","required_signed_w","signed_w"},
        ["node"] = new[]{"temperature_c"},
        ["schedule"] = new[]{"appliance_factor","lighting_factor","occupancy_factor","operating_profile_id","ventilation_runtime_factor"},
        ["setpoint"] = new[]{"cooling_c","heating_c"},
        ["solver"] = new[]{"converged","convergence_attempts","maximum_property_change","property_iterations"},
        ["surface"] = new[]{"absorbed_solar_w","incident_irradiance_wm2","inside_temperature_c","transmitted_solar_w"},
        ["thermal"] = new[]{"air_c","free_float_op_c","mrt_c","operative_c"},
        ["time"] = new[]{"day_type","month","phase","source_hour","step"},
        ["ventilation"] = new[]{"actual_m3s","design_m3s","heat_flow_w","heat_recovery_active","heat_recovery_bypassed","heat_recovery_efficiency","hve_wk","mechanical_active","night_active","return_air_previous_c","runtime_source","scheduled_m3s","supply_air_c","supply_source"},
    };
    private readonly HashSet<string> _canvasQuantities=new(StringComparer.OrdinalIgnoreCase);
    private string _focusedCategory="ventilation";
    internal IReadOnlyCollection<string> CanvasQuantities=>_canvasQuantities;
    internal string FocusedCategory=>_focusedCategory;
    internal static IReadOnlyList<string> SignalsFor(string category)=>
        SignalDetails.TryGetValue(category,out var values)?values:Array.Empty<string>();
    internal void ToggleSignal(string category,string quantity)
    {
        if(!SignalsFor(category).Contains(quantity,StringComparer.Ordinal))return;
        _canvasActive=true;_focusedCategory=category;
        // Clicking an individual signal after selecting the whole category intentionally
        // switches that category to a narrow, exact list (rather than also recording all).
        _canvasCategories.Remove(category);
        var id=category+"."+quantity;
        if(!_canvasQuantities.Add(id))_canvasQuantities.Remove(id);
        ExpireSolution(true);
    }
    internal bool CanvasActive=>_canvasActive;
    internal IReadOnlyCollection<string> CanvasCategories=>_canvasCategories;
    internal IReadOnlyCollection<string> CanvasZones=>_canvasZones;
    internal bool CanvasZonesOverride=>_canvasZonesOverride;
    internal EawHourlyTraceStorageMode CanvasStorage=>_canvasStorage;
    internal IReadOnlyList<(string Id,string Label)> AvailableZones=>_availableZones;
    internal static IReadOnlyList<(string Category,string Title,string Preview)> Catalog=>SignalGroups;

    internal void SetCanvasActive(bool active)
    {
        _canvasActive=active;
        if(active && _canvasCategories.Count==0 && _canvasQuantities.Count==0)_canvasCategories.Add("ventilation");
        ExpireSolution(true);
    }
    internal void ToggleCategory(string category)
    {
        if(!SignalGroups.Any(x=>string.Equals(x.Category,category,StringComparison.Ordinal)))return;
        if(!_canvasActive)_canvasActive=true;
        _focusedCategory=category;
        foreach(var item in _canvasQuantities.Where(q=>q.StartsWith(category+".",StringComparison.OrdinalIgnoreCase)).ToArray())_canvasQuantities.Remove(item);
        if(!_canvasCategories.Add(category))_canvasCategories.Remove(category);
        ExpireSolution(true);
    }
    internal void ToggleZone(string zoneId)
    {
        if(!_availableZones.Any(x=>string.Equals(x.Id,zoneId,StringComparison.Ordinal)))return;
        _canvasActive=true;
        _canvasZonesOverride=true;
        if(!_canvasZones.Add(zoneId))_canvasZones.Remove(zoneId);
        ExpireSolution(true);
    }
    internal void SelectAllZones()
    {
        _canvasActive=true;_canvasZonesOverride=true;_canvasZones.Clear();
        ExpireSolution(true);
    }
    internal void SetCanvasStorage(EawHourlyTraceStorageMode storage)
    {
        _canvasStorage=storage;_canvasActive=true;ExpireSolution(true);
    }
#if !GRASSHOPPER_STUBS
    public override void CreateAttributes()=>m_attributes=new TraceSettingsCanvasAttributes(this);
    public override bool Write(GH_IWriter writer)
    {
        writer.SetBoolean("TraceV31CanvasActive",_canvasActive);
        writer.SetBoolean("TraceV31ZonesOverride",_canvasZonesOverride);
        writer.SetString("TraceV31Categories",string.Join("|",_canvasCategories.OrderBy(x=>x,StringComparer.Ordinal)));
        writer.SetString("TraceV31Zones",string.Join("|",_canvasZones.OrderBy(x=>x,StringComparer.Ordinal)));
        writer.SetString("TraceV31Quantities",string.Join("|",_canvasQuantities.OrderBy(x=>x,StringComparer.Ordinal)));
        writer.SetString("TraceV31Focus",_focusedCategory);
        writer.SetInt32("TraceV31Storage",(int)_canvasStorage);
        return base.Write(writer);
    }
    public override bool Read(GH_IReader reader)
    {
        _canvasCategories.Clear();_canvasQuantities.Clear();_canvasZones.Clear();
        _canvasActive=reader.ItemExists("TraceV31CanvasActive")&&reader.GetBoolean("TraceV31CanvasActive");
        _canvasZonesOverride=reader.ItemExists("TraceV31ZonesOverride")&&reader.GetBoolean("TraceV31ZonesOverride");
        if(reader.ItemExists("TraceV31Categories"))
            foreach(var c in reader.GetString("TraceV31Categories").Split('|',StringSplitOptions.RemoveEmptyEntries))
                if(SignalGroups.Any(x=>x.Category==c))_canvasCategories.Add(c);
        if(reader.ItemExists("TraceV31Quantities"))
            foreach(var q in reader.GetString("TraceV31Quantities").Split('|',StringSplitOptions.RemoveEmptyEntries))
            {
                var dot=q.IndexOf('.');
                if(dot>0&&SignalsFor(q[..dot]).Contains(q[(dot+1)..],StringComparer.Ordinal))_canvasQuantities.Add(q);
            }
        if(reader.ItemExists("TraceV31Focus")&&SignalGroups.Any(x=>x.Category==reader.GetString("TraceV31Focus")))
            _focusedCategory=reader.GetString("TraceV31Focus");
        if(reader.ItemExists("TraceV31Zones"))
            foreach(var z in reader.GetString("TraceV31Zones").Split('|',StringSplitOptions.RemoveEmptyEntries))_canvasZones.Add(z);
        if(reader.ItemExists("TraceV31Storage")&&Enum.IsDefined(typeof(EawHourlyTraceStorageMode),reader.GetInt32("TraceV31Storage")))
            _canvasStorage=(EawHourlyTraceStorageMode)reader.GetInt32("TraceV31Storage");
        return base.Read(reader);
    }
#endif


    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document,this,0,"Mode",new[]{
            new EawValueListItemSpec("Basic","\"BASIC\"",true),new EawValueListItemSpec("Thermal","\"THERMAL\"",false),new EawValueListItemSpec("Controls","\"CONTROLS\"",false),
            new EawValueListItemSpec("Energy balance","\"ENERGY_BALANCE\"",false),new EawValueListItemSpec("Full validation","\"FULL_VALIDATION\"",false),new EawValueListItemSpec("Custom","\"CUSTOM\"",false),new EawValueListItemSpec("Off","\"OFF\"",false)});
        EawCanvasControlFactory.ScheduleValueList(document,this,1,"Storage",new[]{new EawValueListItemSpec("Auto","\"AUTO\"",true),new EawValueListItemSpec("Memory","\"MEMORY\"",false),new EawValueListItemSpec("Stream to disk","\"STREAM_TO_DISK\"",false)});
    }

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddTextParameter("Mode","Mode","OFF, BASIC, THERMAL, CONTROLS, ENERGY_BALANCE, FULL_VALIDATION or CUSTOM.",GH_ParamAccess.item);
        p.AddTextParameter("Storage","Storage","AUTO, MEMORY or STREAM_TO_DISK. AUTO uses disk for long/full captures.",GH_ParamAccess.item);
        var c=p.AddTextParameter("Custom","Custom","CUSTOM categories or category.quantity identifiers.",GH_ParamAccess.list);p[c].Optional=true;
        var z=p.AddTextParameter("Zone IDs","Zones","Optional ZoneId filter.",GH_ParamAccess.list);p[z].Optional=true;
        // Persist -1 as the Grasshopper input default, not only a SolveInstance local
        // fallback. The ports must be optional to support old .gh files whose
        // Start/End were never supplied or persisted.
        var startStep=p.AddIntegerParameter("Start Step","Start","Optional first global solver step; -1 means beginning.",GH_ParamAccess.item,-1);
        p[startStep].Optional=true;
        var endStep=p.AddIntegerParameter("End Step","End","Optional last global solver step; -1 means end.",GH_ParamAccess.item,-1);
        p[endStep].Optional=true;
        var d=p.AddTextParameter("Directory","Directory","Optional trace working directory. Empty uses the OS temporary trace directory.",GH_ParamAccess.item);p[d].Optional=true;
        var m=p.AddGenericParameter("Model","Model","Optional frozen EPB Model to list actual Zone IDs in the canvas editor. Connect the same Model used by Calculate.",GH_ParamAccess.item);p[m].Optional=true;
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Settings","Settings","EawHourlyTraceSettings for Calculate.",GH_ParamAccess.item);
        p.AddTextParameter("Report","Report","Resolved capture/storage policy and whether the canvas editor overrides wired Mode/Custom categories.",GH_ParamAccess.item);
        p.AddTextParameter("Requested Signals","Signals","Requested category.quantity signals; actual captured signal availability is reported by Calculate -> Validation Trace Reader.",GH_ParamAccess.list);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var modeText="BASIC";var storageText="AUTO";var start=-1;var end=-1;var directory=string.Empty;
        da.GetData(0,ref modeText);da.GetData(1,ref storageText);da.GetData(4,ref start);da.GetData(5,ref end);da.GetData(6,ref directory);
        var custom=new List<string>();var zones=new List<string>();da.GetDataList(2,custom);da.GetDataList(3,zones);
        try
        {
            // Resolve authoritatively from the same frozen model as Calculate.
            // Do not infer ZoneIds from labels, order, numeric indices or a different model.
            object? rawModel=null;
            da.GetData(7,ref rawModel);
            for(var i=0;i<5&&rawModel is IGH_Goo goo;i++)
            {
                var next=goo.ScriptVariable();
                if(next is null||ReferenceEquals(next,rawModel))break;
                rawModel=next;
            }
            if(rawModel is not null && rawModel is not IVANCALC.Eaw.Grasshopper.Goo.EawModel)
                throw new ArgumentException("Model must be the frozen EAW Model output from EPB Model (not a Building Model or surface Goo).");
            var model=rawModel as IVANCALC.Eaw.Grasshopper.Goo.EawModel;
            _availableZones=model?.ResolvedEpbModel?.BuildingModel.Zones
                .Select(z=>(Id:z.ZoneId,Label:string.IsNullOrWhiteSpace(z.SourceGroup)?z.ZoneId:$"{z.ZoneId} · {z.SourceGroup}"))
                .OrderBy(z=>z.Id,StringComparer.Ordinal).ToArray() ?? Array.Empty<(string Id,string Label)>();
            var mode=_canvasActive?EawHourlyTraceMode.Custom:ParseMode(modeText);
            var storage=_canvasActive?_canvasStorage:ParseStorage(storageText);
            if(_canvasActive)custom=_canvasCategories.Concat(_canvasQuantities).OrderBy(x=>x,StringComparer.Ordinal).ToList();
            if(_canvasActive && _canvasZonesOverride)zones=_canvasZones.OrderBy(x=>x,StringComparer.Ordinal).ToList();
            if(_availableZones.Length>0 && zones.Any(z=>!_availableZones.Any(a=>a.Id==z)))
                throw new ArgumentException("Selected Zone IDs do not belong to the connected frozen Model: " + string.Join(", ", zones.Where(z=>!_availableZones.Any(a=>a.Id==z))));
            var categories=custom.Where(x=>!string.IsNullOrWhiteSpace(x)&&!x.Contains(".",StringComparison.Ordinal)).Select(x=>x.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var quantities=custom.Where(x=>!string.IsNullOrWhiteSpace(x)&&x.Contains(".",StringComparison.Ordinal)).Select(x=>x.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var settings=new EawHourlyTraceSettings
            {
                Mode=mode,StorageMode=storage,CustomCategories=categories,CustomQuantities=quantities,
                ZoneIds=zones.Where(x=>!string.IsNullOrWhiteSpace(x)).Select(x=>x.Trim()).Distinct(StringComparer.Ordinal).ToArray(),
                StartStep=start<0?null:start,EndStep=end<0?null:end,OutputDirectory=string.IsNullOrWhiteSpace(directory)?null:directory.Trim(),
            };
            settings.Validate();
            da.SetData(0,settings);
            var requested=settings.Mode==EawHourlyTraceMode.Custom
                ? settings.CustomCategories.OrderBy(x=>x,StringComparer.Ordinal).SelectMany(c=>SignalGroups.Where(x=>x.Category==c).Select(x=>$"{c}.* : {x.Preview}"))
                    .Concat(settings.CustomQuantities.Select(x=>$"{x} (exact signal)"))
                    .ToArray()
                : new[]{"Preset " + settings.Mode + ": expanded by the native trace capture policy (not a recorded-signal inventory)."};
            da.SetData(1,$"Validation Trace: policy={(_canvasActive?"CANVAS CUSTOM":"WIRED INPUTS")}; mode={settings.Mode}; storage={settings.StorageMode}; requested={string.Join(",",settings.CustomCategories)}; zones={(settings.ZoneIds.Count==0?"ALL":string.Join(",",settings.ZoneIds))}; model-zone-list={_availableZones.Length}; steps={settings.StartStep?.ToString()??"start"}..{settings.EndStep?.ToString()??"end"}. Only requested categories are recorded. Actual recorded signals (possibly fewer) are available from Calculate -> Trace Reader. Initialization/reporting basis is decided by Calculate.");
            da.SetDataList(2,requested);
        }
        catch(Exception ex)
        {
            AddRuntimeMessage(GH_RuntimeMessageLevel.Error,ex.Message);da.SetData(0,null);da.SetData(1,"Invalid Validation Trace Settings: "+ex.Message);da.SetDataList(2,Array.Empty<string>());
        }
    }

#if !GRASSHOPPER_STUBS
    /// <summary>Zone-Manager-style in-canvas authoring. No dialogs, popup windows or
    /// generated standalone GH components. Source GUID and existing input slots stay frozen.</summary>
    private sealed class TraceSettingsCanvasAttributes : GH_ComponentAttributes
    {
        private readonly EawHourlyTraceSettingsComponent _owner;
        private RectangleF _component, _panel, _activate, _allZones, _zonePrev, _zoneNext, _signalPrev, _signalNext;
        private readonly List<(RectangleF Rect,string Id)> _categoryHits=new();
        private readonly List<(RectangleF Rect,string Id)> _signalHits=new();
        private readonly List<(RectangleF Rect,string Id)> _zoneHits=new();
        private readonly List<(RectangleF Rect,EawHourlyTraceStorageMode Storage)> _storageHits=new();
        private int _zonePage;
        private int _signalPage;
        private const float Width=724f, Height=804f;
        private const int ZonePageSize=8, SignalPageSize=17;
        public TraceSettingsCanvasAttributes(EawHourlyTraceSettingsComponent owner):base(owner){_owner=owner;}
        protected override void Layout()
        {
            base.Layout();_component=Bounds;
            _panel=new RectangleF(_component.Right+18,_component.Y,Width,Height);
            Bounds=RectangleF.Union(_component,_panel);
        }
        protected override void Render(GH_Canvas canvas,Graphics g,GH_CanvasChannel channel)
        {
            var completeBounds=Bounds;
            Bounds=_component;
            base.Render(canvas,g,channel);
            Bounds=completeBounds;
            if(channel!=GH_CanvasChannel.Objects)return;
            _categoryHits.Clear();_signalHits.Clear();_zoneHits.Clear();_storageHits.Clear();
            using var background=new SolidBrush(Color.FromArgb(250,251,252));
            using var border=new Pen(Color.FromArgb(145,153,165));
            using var text=new SolidBrush(Color.FromArgb(40,46,55));
            using var muted=new SolidBrush(Color.FromArgb(102,111,122));
            using var bold=new Font("Segoe UI",11f,FontStyle.Bold,GraphicsUnit.Pixel);
            using var normal=new Font("Segoe UI",10f,FontStyle.Regular,GraphicsUnit.Pixel);
            using var small=new Font("Segoe UI",9f,FontStyle.Regular,GraphicsUnit.Pixel);
            g.FillRectangle(background,_panel);
            g.DrawRectangle(border,_panel.X,_panel.Y,_panel.Width,_panel.Height);
            var x=_panel.X;var y=_panel.Y;
            g.DrawString("VALIDATION TRACE  /  SELECT CAPTURE",bold,text,x+12,y+10);
            g.DrawString("Requested signals only; actual availability is reported by Trace Reader",small,muted,x+12,y+29);
            _activate=new RectangleF(x+Width-184,y+8,171,29);
            DrawButton(g,_activate,_owner.CanvasActive?"CANVAS ACTIVE":"ENABLE CANVAS",_owner.CanvasActive);
            if(!_owner.CanvasActive)
                g.DrawString("Legacy connected inputs are active until you enable this editor.",small,muted,x+12,y+49);
            else
                g.DrawString("Custom capture from checked groups / signals. Click a zone to select it.",small,muted,x+12,y+49);
            g.DrawLine(Pens.LightGray,x+10,y+67,x+Width-10,y+67);
            g.DrawString("SIGNAL GROUPS  (click for all)",bold,text,x+14,y+75);
            var right=x+318;
            g.DrawString("INDIVIDUAL SIGNALS  (click for exact capture)",bold,text,right,y+75);
            for(var i=0;i<SignalGroups.Length;i++)
            {
                var group=SignalGroups[i];
                var r=new RectangleF(x+12,y+98+i*22,298,20);
                var all=_owner.CanvasCategories.Contains(group.Category);
                var partial=_owner.CanvasQuantities.Any(q=>q.StartsWith(group.Category+".",StringComparison.OrdinalIgnoreCase));
                DrawSelection(g,r,all?"[x]":partial?"[~]":"[ ]",group.Title,all||partial);
                _categoryHits.Add((r,group.Category));
            }
            var signals=SignalsFor(_owner.FocusedCategory);
            var maxSignalPages=Math.Max(1,(signals.Count+SignalPageSize-1)/SignalPageSize);
            _signalPage=Math.Clamp(_signalPage,0,maxSignalPages-1);
            g.DrawString("Category: "+_owner.FocusedCategory,small,muted,right,y+96);
            var first=_signalPage*SignalPageSize;
            for(var i=0;i<SignalPageSize && first+i<signals.Count;i++)
            {
                var signal=signals[first+i];
                var r=new RectangleF(right,y+115+i*20,390,19);
                var all=_owner.CanvasCategories.Contains(_owner.FocusedCategory);
                var selected=_owner.CanvasQuantities.Contains(_owner.FocusedCategory+"."+signal);
                DrawSelection(g,r,all?"[x]":selected?"[x]":"[ ]",signal,selected||all);
                _signalHits.Add((r,signal));
            }
            if(signals.Count==0)g.DrawString("Use the group capture. Exact signal list is not registered.",small,muted,right,y+124);
            _signalPrev=new RectangleF(right+210,y+452,66,23);
            _signalNext=new RectangleF(right+285,y+452,66,23);
            if(maxSignalPages>1){DrawButton(g,_signalPrev,"<",false);DrawButton(g,_signalNext,">",false);
                g.DrawString($"Page {_signalPage+1}/{maxSignalPages}",small,muted,right,y+460);}
            g.DrawLine(Pens.LightGray,x+10,y+477,x+Width-10,y+477);
            g.DrawString("ZONE FILTER — exact frozen ZoneIds",bold,text,x+14,y+490);
            _allZones=new RectangleF(right+250,y+484,134,25);
            DrawButton(g,_allZones,"ALL ZONES",_owner.CanvasZonesOverride&&_owner.CanvasZones.Count==0);
            var zoneCount=_owner.AvailableZones.Count;
            var pages=Math.Max(1,(zoneCount+ZonePageSize-1)/ZonePageSize);
            _zonePage=Math.Clamp(_zonePage,0,pages-1);
            if(zoneCount==0)
                g.DrawString("Connect the same EAW Model to input 7, or wire Zone IDs (input 3).",normal,muted,x+15,y+518);
            else
            {
                for(var i=0;i<ZonePageSize && (_zonePage*ZonePageSize+i)<zoneCount;i++)
                {
                    var zone=_owner.AvailableZones[_zonePage*ZonePageSize+i];
                    var column=i%2;var line=i/2;
                    var r=new RectangleF(x+14+column*342,y+521+line*29,330,27);
                    var selected=_owner.CanvasZonesOverride && _owner.CanvasZones.Contains(zone.Id);
                    DrawSelection(g,r,selected?"[x]":"[ ]",Shorten(zone.Label,45),selected);
                    _zoneHits.Add((r,zone.Id));
                }
            }
            _zonePrev=new RectangleF(x+14,y+646,76,25);
            _zoneNext=new RectangleF(x+98,y+646,76,25);
            DrawButton(g,_zonePrev,"< PREV",false);DrawButton(g,_zoneNext,"NEXT >",false);
            g.DrawString($"Zone page {_zonePage+1}/{pages} | selection: {(_owner.CanvasZonesOverride?(_owner.CanvasZones.Count==0?"ALL":_owner.CanvasZones.Count.ToString()):"Zone IDs input / ALL")}",small,muted,x+194,y+653);
            g.DrawLine(Pens.LightGray,x+10,y+684,x+Width-10,y+684);
            g.DrawString("STORAGE (disk recommended for annual capture)",bold,text,x+14,y+695);
            var opts=new[]{(EawHourlyTraceStorageMode.StreamToDisk,"STREAM TO DISK"),(EawHourlyTraceStorageMode.Auto,"AUTO"),(EawHourlyTraceStorageMode.Memory,"MEMORY")};
            for(var i=0;i<opts.Length;i++)
            {
                var r=new RectangleF(x+14+i*195,y+715,183,30);
                DrawButton(g,r,opts[i].Item2,_owner.CanvasActive&&_owner.CanvasStorage==opts[i].Item1);
                _storageHits.Add((r,opts[i].Item1));
            }
            g.DrawString("For one zone + ventilation: 14 candidate signals/hour; 8,760 reporting hours.",small,muted,x+14,y+752);
            g.DrawString("Selected categories and ZoneIds filter recording at source. No missing signals are synthesized.",small,muted,x+14,y+771);
        }
        private static string Shorten(string s,int n)=>s.Length<=n?s:s[..(n-1)]+"…";
        private static void DrawButton(Graphics g,RectangleF r,string label,bool active)
        {
            using var brush=new SolidBrush(active?Color.FromArgb(206,232,247):Color.FromArgb(238,241,244));
            using var stroke=new Pen(active?Color.FromArgb(36,113,153):Color.FromArgb(166,174,180));
            using var font=new Font("Segoe UI",10f,active?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
            g.FillRectangle(brush,r);g.DrawRectangle(stroke,r.X,r.Y,r.Width,r.Height);
            using var text=new SolidBrush(Color.FromArgb(28,54,67));
            g.DrawString(label,font,text,r.X+8,r.Y+7);
        }
        private static void DrawSelection(Graphics g,RectangleF r,string mark,string label,bool active)
        {
            if(active)using(var high=new SolidBrush(Color.FromArgb(233,244,251)))g.FillRectangle(high,r);
            using var font=new Font("Segoe UI",10f,FontStyle.Regular,GraphicsUnit.Pixel);
            using var text=new SolidBrush(active?Color.FromArgb(18,92,129):Color.FromArgb(64,70,77));
            g.DrawString(mark+"  "+label,font,text,r.X+3,r.Y+3);
        }
        public override GH_ObjectResponse RespondToMouseDown(GH_Canvas sender,GH_CanvasMouseEvent e)
        {
            var p=e.CanvasLocation;
            if(!_panel.Contains(p))return base.RespondToMouseDown(sender,e);
            if(_activate.Contains(p))_owner.SetCanvasActive(!_owner.CanvasActive);
            else if(_allZones.Contains(p))_owner.SelectAllZones();
            else if(_signalPrev.Contains(p))_signalPage=Math.Max(0,_signalPage-1);
            else if(_signalNext.Contains(p))_signalPage=Math.Min(Math.Max(0,(SignalsFor(_owner.FocusedCategory).Count-1)/SignalPageSize),_signalPage+1);
            else if(_zonePrev.Contains(p))_zonePage=Math.Max(0,_zonePage-1);
            else if(_zoneNext.Contains(p))_zonePage=Math.Min(Math.Max(0,(_owner.AvailableZones.Count-1)/ZonePageSize),_zonePage+1);
            else
            {
                var cat=_categoryHits.FirstOrDefault(x=>x.Rect.Contains(p));
                var signal=_signalHits.FirstOrDefault(x=>x.Rect.Contains(p));
                var zone=_zoneHits.FirstOrDefault(x=>x.Rect.Contains(p));
                var storage=_storageHits.FirstOrDefault(x=>x.Rect.Contains(p));
                if(cat.Id is not null){_signalPage=0;_owner.ToggleCategory(cat.Id);}
                else if(signal.Id is not null)_owner.ToggleSignal(_owner.FocusedCategory,signal.Id);
                else if(zone.Id is not null)_owner.ToggleZone(zone.Id);
                else if(storage.Rect.Width>0)_owner.SetCanvasStorage(storage.Storage);
            }
            sender.Invalidate();
            return GH_ObjectResponse.Handled;
        }
    }
#endif

    private static EawHourlyTraceMode ParseMode(string value)=>value.Trim().ToUpperInvariant().Replace(" ","_").Replace("-","_") switch
    {
        "OFF"=>EawHourlyTraceMode.Off,"BASIC"=>EawHourlyTraceMode.Basic,"THERMAL"=>EawHourlyTraceMode.Thermal,"CONTROLS"=>EawHourlyTraceMode.Controls,
        "ENERGY_BALANCE" or "ENERGYBALANCE"=>EawHourlyTraceMode.EnergyBalance,"FULL_VALIDATION" or "FULLVALIDATION" or "FULL"=>EawHourlyTraceMode.FullValidation,"CUSTOM"=>EawHourlyTraceMode.Custom,
        var v=>throw new ArgumentOutOfRangeException(nameof(value),value,$"Unsupported Hourly Trace mode '{v}'."),
    };
    private static EawHourlyTraceStorageMode ParseStorage(string value)=>value.Trim().ToUpperInvariant().Replace(" ","_").Replace("-","_") switch
    {
        "AUTO"=>EawHourlyTraceStorageMode.Auto,"MEMORY"=>EawHourlyTraceStorageMode.Memory,"STREAM_TO_DISK" or "STREAMTODISK" or "DISK"=>EawHourlyTraceStorageMode.StreamToDisk,
        var v=>throw new ArgumentOutOfRangeException(nameof(value),value,$"Unsupported Hourly Trace storage '{v}'."),
    };
}

/// <summary>Read one recorded hourly signal without materializing the entire trace inside the EAW Result object.</summary>
public sealed class EawHourlyTraceReaderComponent : GH_Component
{
    public EawHourlyTraceReaderComponent():base("Validation Trace Reader","Trace Reader","Read a filtered hourly or monthly signal from a validation-trace handle.","EAW","08 Validation") { }
    public override Guid ComponentGuid=>new("7a547ef6-91a9-4d85-80a6-d7650806ac2e");

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Trace","Trace","Validation Trace handle from Calculate.",GH_ParamAccess.item);
        var c=p.AddTextParameter("Category","Category","Optional category, e.g. thermal, ventilation, gains, surface, node, control, balance, solver.",GH_ParamAccess.item);p[c].Optional=true;
        var q=p.AddTextParameter("Quantity","Quantity","Quantity or category.quantity, e.g. thermal.air_c or ventilation.actual_m3s.",GH_ParamAccess.item);p[q].Optional=true;
        var s=p.AddTextParameter("Scope","Scope","Optional GLOBAL, ZONE, SURFACE, OPENING, THERMALNODE, CONTROL, SYSTEM or DIAGNOSTIC.",GH_ParamAccess.item);p[s].Optional=true;
        var z=p.AddTextParameter("Zone ID","Zone","Optional ZoneId.",GH_ParamAccess.item);p[z].Optional=true;
        var o=p.AddTextParameter("Object ID","Object","Optional SurfaceElementId, OpeningId or ControlId.",GH_ParamAccess.item);p[o].Optional=true;
        p.AddIntegerParameter("Start Step","Start","First global step; -1 means no lower bound.",GH_ParamAccess.item);
        p.AddIntegerParameter("End Step","End","Last global step; -1 means no upper bound.",GH_ParamAccess.item);
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddNumberParameter("Values","Values","Numeric values in time order.",GH_ParamAccess.list);
        p.AddTextParameter("Text","Text","Text/control-state values in time order.",GH_ParamAccess.list);
        p.AddTextParameter("Unit","Unit","Signal unit; 'mixed' if the query spans multiple units.",GH_ParamAccess.item);
        p.AddIntegerParameter("Step","Step","Calculation step for each returned record. For native MONTHLY this is month index 0..11; hourly methods use the global solver step.",GH_ParamAccess.list);
        p.AddTextParameter("Time","Time","Real timestamp for hourly traces; Month 01..12 / Annual period label for native monthly traces.",GH_ParamAccess.list);
        p.AddIntegerParameter("Node","Node","Thermal node index for node records; 0 for non-node records.",GH_ParamAccess.list);
        p.AddTextParameter("Available","Available","All category.quantity identifiers recorded in this trace.",GH_ParamAccess.list);
        p.AddTextParameter("Report","Report","Reader report.",GH_ParamAccess.item);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        object? raw=null;if(!da.GetData(0,ref raw)){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,"Trace is required.");return;}
        var handle=Unwrap(raw) as EawHourlyTraceHandle;if(handle is null){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,"Trace input is not an EawHourlyTraceHandle.");return;}
        var category=string.Empty;var quantity=string.Empty;var scopeText=string.Empty;var zone=string.Empty;var obj=string.Empty;var start=-1;var end=-1;
        da.GetData(1,ref category);da.GetData(2,ref quantity);da.GetData(3,ref scopeText);da.GetData(4,ref zone);da.GetData(5,ref obj);da.GetData(6,ref start);da.GetData(7,ref end);
        try
        {
            var query=new EawHourlyTraceQuery
            {
                Category=string.IsNullOrWhiteSpace(category)?null:category.Trim(),Quantity=string.IsNullOrWhiteSpace(quantity)?null:quantity.Trim(),
                Scope=ParseScope(scopeText),ZoneId=string.IsNullOrWhiteSpace(zone)?null:zone.Trim(),ObjectId=string.IsNullOrWhiteSpace(obj)?null:obj.Trim(),
                StartStep=start<0?null:start,EndStep=end<0?null:end,
            };
            var result=EawHourlyTraceReader.Read(handle,query);var rows=result.Records;
            da.SetDataList(0,rows.Where(x=>x.NumericValue is not null).Select(x=>x.NumericValue!.Value));
            da.SetDataList(1,rows.Where(x=>x.TextValue is not null).Select(x=>x.TextValue!));
            da.SetData(2,result.Unit);da.SetDataList(3,rows.Select(x=>x.Step));
            da.SetDataList(4,rows.Select(x=>string.IsNullOrWhiteSpace(x.PeriodLabel)
                ? x.Timestamp.ToString("yyyy-MM-dd HH:mm:ss zzz",System.Globalization.CultureInfo.InvariantCulture)
                : x.PeriodLabel));
            da.SetDataList(5,rows.Select(x=>x.NodeIndex??0));da.SetDataList(6,result.Available);da.SetData(7,result.Report);
        }
        catch(Exception ex){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,ex.Message);da.SetData(7,"Trace read failed: "+ex.Message);}
    }

    private static EawHourlyTraceScope? ParseScope(string value)
    {
        if(string.IsNullOrWhiteSpace(value))return null;var v=value.Trim().ToUpperInvariant().Replace("_",string.Empty).Replace(" ",string.Empty);
        return v switch{"GLOBAL"=>EawHourlyTraceScope.Global,"ZONE"=>EawHourlyTraceScope.Zone,"SURFACE"=>EawHourlyTraceScope.Surface,"OPENING" or "WINDOW"=>EawHourlyTraceScope.Opening,"THERMALNODE" or "NODE"=>EawHourlyTraceScope.ThermalNode,"CONTROL"=>EawHourlyTraceScope.Control,"SYSTEM"=>EawHourlyTraceScope.System,"DIAGNOSTIC" or "DIAGNOSTICS"=>EawHourlyTraceScope.Diagnostic,_=>throw new ArgumentOutOfRangeException(nameof(value),value,"Unknown Validation Trace scope.")};
    }
    private static object? Unwrap(object? value){object? current=value;for(var i=0;i<5&&current is not null;i++){if(current is IGH_Goo goo){var next=goo.ScriptVariable();if(next is not null&&!ReferenceEquals(next,current)){current=next;continue;}}break;}return current;}
}

/// <summary>Export a trace as a deterministic portable .eawtrace.zip validation bundle.</summary>
public sealed class EawHourlyTraceExportComponent : GH_Component
{
    public EawHourlyTraceExportComponent():base("Validation Trace Export","Trace Export","Export hourly/monthly validation instrumentation as a deterministic .eawtrace.zip bundle.","EAW","08 Validation") { }
    public override Guid ComponentGuid=>new("19fb7b75-6020-4c2a-8266-7d81ab26cb7f");

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Trace","Trace","Validation Trace handle from Calculate.",GH_ParamAccess.item);
        p.AddTextParameter("File","File","Target path. The .eawtrace.zip suffix is appended when missing.",GH_ParamAccess.item);
        p.AddBooleanParameter("Export","Export","Write the bundle.",GH_ParamAccess.item);
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddTextParameter("File","File","Exported bundle path.",GH_ParamAccess.item);p.AddTextParameter("Report","Report","Export report.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da)
    {
        object? raw=null;var file=string.Empty;var run=false;if(!da.GetData(0,ref raw)){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,"Trace is required.");return;}da.GetData(1,ref file);da.GetData(2,ref run);
        var handle=Unwrap(raw) as EawHourlyTraceHandle;if(handle is null){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,"Trace input is not an EawHourlyTraceHandle.");return;}
        if(!run){da.SetData(0,string.Empty);da.SetData(1,$"Export is false. Trace {handle.TraceId} remains available at {handle.StorageLocation}.");return;}
        if(string.IsNullOrWhiteSpace(file)){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,"File path is required when Export is true.");return;}
        try{var path=EawHourlyTraceExporter.Export(handle,file.Trim());da.SetData(0,path);da.SetData(1,$"Validation trace exported: {path}; basis={handle.TemporalBasis}; method={handle.CalculationMethod}; quantities={handle.AvailableQuantities.Count}; no synthetic hourly final energy is fabricated.");}
        catch(Exception ex){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,ex.Message);da.SetData(1,"Trace export failed: "+ex.Message);}
    }
    private static object? Unwrap(object? value){object? current=value;for(var i=0;i<5&&current is not null;i++){if(current is IGH_Goo goo){var next=goo.ScriptVariable();if(next is not null&&!ReferenceEquals(next,current)){current=next;continue;}}break;}return current;}
}
