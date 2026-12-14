using System.Drawing;
using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Runtime;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>
/// Task-based canvas authoring. A workflow is a complete engineering task, not an interface difficulty level.
/// The public selector deliberately exposes no Standard/Advanced/Hourly Full compatibility modes.
/// </summary>
public sealed class EawCreateWorkflowComponent : GH_Component
{
    private bool _createWasTrue;

    public EawCreateWorkflowComponent()
        : base("Create Workflow", "Create Workflow",
            "Creates one complete task-based EAW authoring graph. Workflows are defined by engineering purpose (AT2025, hourly simulation, mixed-use assignments, systems, solar, external raytracing, adaptive envelope or envelope QA), never by a Standard/Advanced difficulty level. Right-click for built-in validation examples, self-test and comparison catalogue.",
            "EAW", "00 Workflow") { }

    public override Guid ComponentGuid => new("83490819-0b52-58fe-b170-276588f34f0d");
    public override GH_Exposure Exposure => GH_Exposure.primary;

    protected override void RegisterInputParams(GH_InputParamManager pManager)
    {
        pManager.AddBooleanParameter("Create", "Create", "Set True once to create the selected workflow to the right of this component.", GH_ParamAccess.item);
        pManager.AddTextParameter("Workflow", "Workflow", "Finished engineering task to author.", GH_ParamAccess.item);
        pManager[1].Optional = true;
    }

    protected override void RegisterOutputParams(GH_OutputParamManager pManager)
    {
        pManager.AddTextParameter("Status", "Status", "Workflow creation status and purpose.", GH_ParamAccess.item);
        pManager.AddIntegerParameter("Created Components", "Count", "Number of EAW workflow components created by the last operation.", GH_ParamAccess.item);
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleBooleanToggle(document, this, 0, "Create Workflow", false);
        EawCanvasControlFactory.ScheduleValueList(document, this, 1, "Workflow", EawWorkflowBuilder.Definitions
            .Select((x, i) => new EawValueListItemSpec(x.Name, $"\"{x.Id}\"", i == 0)).ToArray());
    }

#if !GRASSHOPPER_STUBS
    protected override void AppendAdditionalComponentMenuItems(System.Windows.Forms.ToolStripDropDown menu)
    {
        base.AppendAdditionalComponentMenuItems(menu);
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add("Validation: create residential gas example (.gh)", null, (_, _) => NativeWorkflow.Run(false));
        menu.Items.Add("Validation: run Quick production self-test", null, (_, _) => NativeWorkflow.Run(true));
        menu.Items.Add("Validation: export 44-case comparison catalogue", null, (_, _) => NativeWorkflow.ExportCatalogue());
    }
#endif

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var create = false;
        da.GetData(0, ref create);
        var workflow = EawWorkflowBuilder.DefaultWorkflowId;
        da.GetData(1, ref workflow);
        var definition = EawWorkflowBuilder.Resolve(workflow);

        if (!create)
        {
            _createWasTrue = false;
            da.SetData(0, $"Ready — {definition.Name}. {definition.Description} Set Create=True to generate the connected task graph.");
            da.SetData(1, 0);
            return;
        }
        if (_createWasTrue)
        {
            da.SetData(0, "Workflow already created for the current True pulse. Toggle Create False → True to create another copy.");
            da.SetData(1, 0);
            return;
        }
        _createWasTrue = true;

        var validation = EawWorkflowBuilder.Validate(definition);
        if (!validation.IsValid)
            throw new InvalidOperationException($"Workflow '{definition.Name}' failed structural validation: {string.Join("; ", validation.Errors)}");

#if GRASSHOPPER_STUBS
        da.SetData(0, $"{definition.Name} workflow shape validated. Canvas authoring is available in Rhino/Grasshopper runtime.");
        da.SetData(1, definition.Nodes.Count);
#else
        var document = OnPingDocument();
        if (document is null)
        {
            da.SetData(0, "No active Grasshopper document.");
            da.SetData(1, 0);
            return;
        }
        var origin = Attributes?.Pivot ?? new PointF(0, 0);
        document.ScheduleSolution(1, doc => EawWorkflowBuilder.Create(definition.Id, doc, new PointF(origin.X + 320, origin.Y)));
        da.SetData(0, $"{definition.Name} workflow creation scheduled. {definition.Description}");
        da.SetData(1, definition.Nodes.Count);
#endif
    }
}

public sealed record EawWorkflowNodeSpec(string Key, string ComponentId, float X, float Y, bool Terminal = false);
public sealed record EawWorkflowLinkSpec(string From, string Output, string To, string Input);
public sealed record EawWorkflowDefinition(string Id, string Name, string Description, IReadOnlyList<EawWorkflowNodeSpec> Nodes, IReadOnlyList<EawWorkflowLinkSpec> Links);
public sealed record EawWorkflowValidationResult(bool IsValid, IReadOnlyList<string> Errors);

public static class EawWorkflowBuilder
{
    public const string DefaultWorkflowId = "AT2025_ENERGIEAUSWEIS";

    private static EawWorkflowNodeSpec N(string key, string componentId, float x, float y, bool terminal = false) => new(key, componentId, x, y, terminal);
    private static EawWorkflowLinkSpec L(string from, string output, string to, string input) => new(from, output, to, input);

    public static IReadOnlyList<EawWorkflowDefinition> Definitions { get; } = new[]
    {
        At2025(), Hourly(), MixedUse(), SystemsRenewables(), SolarShading(), ExternalRaytracing(), AdaptiveEnvelope(), EnvelopeQa()
    };

    public static EawWorkflowDefinition Resolve(string? value)
    {
        var token = (value ?? DefaultWorkflowId).Trim();
        var normalized = Normalize(token);
        var result = Definitions.FirstOrDefault(x => Normalize(x.Id) == normalized || Normalize(x.Name) == normalized);
        if (result is not null) return result;
        if (normalized is "STANDARD" or "ADVANCED" or "HOURLYFULL")
            throw new ArgumentException($"Workflow mode '{value}' was removed. Create Workflow now uses finished engineering tasks; choose one of: {string.Join(", ", Definitions.Select(x => x.Name))}.");
        throw new ArgumentException($"Unknown workflow '{value}'. Choose one of: {string.Join(", ", Definitions.Select(x => x.Name))}.");
    }

    public static int Create(string workflow, GH_Document document, PointF origin) => Create(Resolve(workflow), document, origin);

    public static int Create(EawWorkflowDefinition definition, GH_Document document, PointF origin)
    {
        var validation = Validate(definition);
        if (!validation.IsValid) throw new InvalidOperationException($"Workflow '{definition.Name}' is invalid: {string.Join("; ", validation.Errors)}");

        var created = new Dictionary<string, GH_Component>(StringComparer.Ordinal);
        foreach (var node in definition.Nodes)
        {
            var component = CreateComponent(node.ComponentId);
            if (component.Exposure == GH_Exposure.hidden)
                throw new InvalidOperationException($"Workflow '{definition.Name}' attempts to create hidden/deprecated component '{component.Name}' ({node.ComponentId}).");
            component.CreateAttributes();
            if (component.Attributes is not null) component.Attributes.Pivot = new PointF(origin.X + node.X, origin.Y + node.Y);
            document.AddObject(component, false);
            created.Add(node.Key, component);
            ConfigureNodeDefaults(document, definition.Id, node.Key, component, origin);
        }

        foreach (var link in definition.Links)
        {
            var source = created[link.From];
            var target = created[link.To];
            var output = Param(source.Params.Output, link.Output, $"{link.From} output");
            var input = Param(target.Params.Input, link.Input, $"{link.To} input");
            input.AddSource(output);
        }
#if !GRASSHOPPER_STUBS
        if(string.Equals(definition.Id,"EXTERNAL_RAYTRACING",StringComparison.Ordinal) && created.TryGetValue("climate",out var climate) && created.TryGetValue("external-solar",out var externalSolar))
            ScheduleSharedExternalSolarEpw(document,climate,externalSolar);
#endif

        return created.Count;
    }

    /// <summary>
    /// Structural authoring gate. Every node must be unique, every link endpoint must exist, and every non-terminal
    /// node must reach a terminal through directed links. Runtime creation additionally rejects hidden components and
    /// resolves links by stable parameter names/nicknames rather than mutable slot numbers.
    /// </summary>
    public static EawWorkflowValidationResult Validate(EawWorkflowDefinition definition)
    {
        var errors = new List<string>();
        var keys = definition.Nodes.Select(x => x.Key).ToArray();
        foreach (var duplicate in keys.GroupBy(x => x, StringComparer.Ordinal).Where(x => x.Count() > 1)) errors.Add($"duplicate node key '{duplicate.Key}'");
        var known = keys.ToHashSet(StringComparer.Ordinal);
        foreach (var link in definition.Links)
        {
            if (!known.Contains(link.From)) errors.Add($"link source '{link.From}' does not exist");
            if (!known.Contains(link.To)) errors.Add($"link target '{link.To}' does not exist");
            if (string.Equals(link.From, link.To, StringComparison.Ordinal)) errors.Add($"self-link on '{link.From}'");
        }
        var terminals = definition.Nodes.Where(x => x.Terminal).Select(x => x.Key).ToHashSet(StringComparer.Ordinal);
        if (terminals.Count == 0) errors.Add("workflow has no terminal result/report/export node");
        var outgoing = definition.Links.GroupBy(x => x.From, StringComparer.Ordinal).ToDictionary(x => x.Key, x => x.Select(y => y.To).Distinct(StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);
        foreach (var node in definition.Nodes.Where(x => !x.Terminal))
            if (!ReachesTerminal(node.Key, outgoing, terminals)) errors.Add($"node '{node.Key}' has no directed path to a workflow terminal");
        return new(errors.Count == 0, errors);
    }

    // Internal aliases keep source-level tests/automation compiling while creating the new task graphs only.
    [Obsolete("Use Create(AT2025_ENERGIEAUSWEIS). Standard is no longer a public workflow mode.")]
    public static int CreateStandard(GH_Document document, PointF origin) => Create("AT2025_ENERGIEAUSWEIS", document, origin);
    [Obsolete("Use Create(SYSTEMS_RENEWABLES). Advanced is no longer a public workflow mode.")]
    public static int CreateAdvanced(GH_Document document, PointF origin) => Create("SYSTEMS_RENEWABLES", document, origin);
    [Obsolete("Use Create(HOURLY_BUILDING_SIMULATION). Hourly Full is no longer a public workflow mode.")]
    public static int CreateHourlyFull(GH_Document document, PointF origin) => Create("HOURLY_BUILDING_SIMULATION", document, origin);
    public static int StandardComponentCount => Resolve("AT2025_ENERGIEAUSWEIS").Nodes.Count;
    public static int AdvancedComponentCount => Resolve("SYSTEMS_RENEWABLES").Nodes.Count;
    public static int AdvancedShelfComponentCount => 0;
    public static int HourlyFullComponentCount => Resolve("HOURLY_BUILDING_SIMULATION").Nodes.Count;

    private static EawWorkflowDefinition At2025() => new(
        "AT2025_ENERGIEAUSWEIS", "AT2025 / Energieausweis",
        "Complete Austrian normative task: AT Climate + Building Model + roof-driven PV + Zone Manager defaults/sets + all-window default Solar Protection + envelope → EPB Model → Calculate → connected Result Export (without Trace Settings) + charts/3D.",
        new[]
        {
            N("climate","phase721.climate",0,0), N("zone","utility.zone-generator",0,400), N("pv","staged.pv",430,0), N("manager","stageg.zone-manager",850,230), N("protection","stageb.solar-protection",430,930), N("window","stageb.window",430,1200),
            N("constructions","stageb.construction-set",900,820),
            N("model","phase722.epb-model",1370,360), N("calculate","eaw.calculate.complete",1770,360),
            N("export","eaw.result.export.v3",2160,650,true),
            N("h5050","h5050.production-report",2160,1050,true),
            N("charts","utility.energy-charts",2160,250,true), N("viewer","utility.energy-3d-viewer",2550,460,true),
        },
        new[]
        {
            L("zone","Roof","pv","PV Surfaces"),
            L("zone","Model","manager","Building Model"), L("pv","Photovoltaic","manager","Photovoltaic"),
            L("zone","Model","constructions","Building Model"), L("window","Window Construction","constructions","Window"), L("protection","Solar Protection","constructions","Default Solar Protection"),
            L("zone","Model","model","Building Model"), L("constructions","Construction Context","model","Constructions"), L("climate","Climate","model","Climate"), L("manager","Assignment Plan","model","Assignment Plan"),
            L("model","EPB Model","calculate","Model"), L("calculate","Result","charts","Result"),
            L("model","EPB Model","export","Model"), L("calculate","Result","export","Result"),
            L("calculate","Validation Trace","export","Validation Trace"),
            L("calculate","Result","h5050","Result"),
            L("zone","Model","viewer","Building Model"), L("calculate","Result","viewer","Result"),
        });

    private static EawWorkflowDefinition Hourly() => new(
        "HOURLY_BUILDING_SIMULATION", "Hourly Building Simulation",
        "Complete EPW-driven ISO 52016 task with Zone Manager ownership, envelope, calculation-ready Assignment Plan, EPB Model, hourly Calculate, connected Result Export (without Trace Settings), Thermal Balance Reader, charts and 3D viewer.",
        new[]
        {
            N("climate","phase721.climate",0,0), N("zone","utility.zone-generator",0,400), N("manager","stageg.zone-manager",430,230), N("window","stageb.window",430,1200),
            N("constructions","stageb.construction-set",900,820),
            N("model","phase722.epb-model",1370,360), N("calculate","eaw.calculate.complete",1770,360), N("reader","utility.thermal-balance-reader",2160,80,true), N("charts","utility.energy-charts",2160,350,true),
            N("export","eaw.result.export.v3",2160,740,true),
            N("viewer","utility.energy-3d-viewer",2550,530,true),
        },
        new[]
        {
            L("zone","Model","manager","Building Model"),
            L("zone","Model","constructions","Building Model"), L("window","Window Construction","constructions","Window"),
            L("zone","Model","model","Building Model"), L("constructions","Construction Context","model","Constructions"), L("climate","Climate","model","Climate"), L("manager","Assignment Plan","model","Assignment Plan"),
            L("model","EPB Model","calculate","Model"), L("calculate","Result","reader","Thermal Balance"), L("calculate","Result","charts","Result"),
            L("model","EPB Model","export","Model"), L("calculate","Result","export","Result"),
            L("calculate","Validation Trace","export","Validation Trace"),
            L("zone","Model","viewer","Building Model"), L("calculate","Result","viewer","Result"),
        });

    private static EawWorkflowDefinition MixedUse() => new(
        "MIXED_USE_ZONE_ASSIGNMENT", "Mixed-use / Zone Assignment",
        "Primary mixed-use task: interactive stable-ID Zone Manager owns mandatory Functional/System Defaults plus custom sets and resolves the calculation-ready Assignment Plan consumed directly by EPB Model.",
        new[]
        {
            N("climate","phase721.climate",0,0), N("zone","utility.zone-generator",0,360), N("manager","stageg.zone-manager",430,300), N("window","stageb.window",430,1250), N("constructions","stageb.construction-set",900,900),
            N("model","phase722.epb-model",1370,430), N("calculate","eaw.calculate.complete",1770,430), N("charts","utility.energy-charts",2160,250,true), N("viewer","utility.energy-3d-viewer",2560,470,true),
        },
        new[]
        {
            L("zone","Model","manager","Building Model"),
            L("zone","Model","constructions","Building Model"), L("window","Window Construction","constructions","Window"),
            L("zone","Model","model","Building Model"), L("constructions","Construction Context","model","Constructions"), L("climate","Climate","model","Climate"), L("manager","Assignment Plan","model","Assignment Plan"),
            L("model","EPB Model","calculate","Model"), L("calculate","Result","charts","Result"), L("zone","Model","viewer","Building Model"), L("calculate","Result","viewer","Result"),
        });

    private static EawWorkflowDefinition SystemsRenewables() => new(
        "SYSTEMS_RENEWABLES", "Systems & Renewables",
        "Connected technical-system task using the canonical Zone Manager. Zone Generator roof surfaces feed Photovoltaic geometry by default; PV and Solar Thermal are carried by Zone Manager into one calculation-ready Assignment Plan for EPB Model.",
        new[]
        {
            N("climate","phase721.climate",0,0), N("zone","utility.zone-generator",0,360), N("pv","staged.pv",430,0), N("solar-thermal","staged.solar-thermal",430,210),
            N("manager","stageg.zone-manager",850,180), N("window","stageb.window",430,1170), N("constructions","stageb.construction-set",850,820),
            N("model","phase722.epb-model",1320,430), N("calculate","eaw.calculate.complete",1720,430), N("charts","utility.energy-charts",2110,360,true),
        },
        new[]
        {
            L("zone","Roof","pv","PV Surfaces"),
            L("zone","Model","manager","Building Model"), L("pv","Photovoltaic","manager","Photovoltaic"), L("solar-thermal","Solar Thermal","manager","Solar Thermal"),
            L("zone","Model","constructions","Building Model"), L("window","Window Construction","constructions","Window"),
            L("zone","Model","model","Building Model"), L("constructions","Construction Context","model","Constructions"), L("climate","Climate","model","Climate"), L("manager","Assignment Plan","model","Assignment Plan"),
            L("model","EPB Model","calculate","Model"), L("calculate","Result","charts","Result"),
        });

    private static EawWorkflowDefinition SolarShading() => new(
        "SOLAR_SHADING", "Solar & Shading",
        "Built-in solar/shading workflow with Zone Manager calculation-ready ownership and default all-window shading ownership. Window Manager can narrow the set; with no selection the Window Set resolves all windows.",
        new[]
        {
            N("climate","phase721.climate",0,0), N("zone","utility.zone-generator",0,360), N("manager","stageg.zone-manager",390,180), N("window","stageb.window",390,1330),
            N("window-manager","stageg.window-manager",780,360), N("window-set","stageg.window-set",1160,360), N("overhang","stageb.overhang",780,600), N("fixed","stageb.fixed-shading",1160,600), N("protection","stageb.solar-protection",780,820),
            N("window-override","stageg.window-override",1540,590), N("constructions","stageb.construction-set",1540,950), N("model","phase722.epb-model",1940,420),
            N("calculate","eaw.calculate.complete",2330,420), N("reader","utility.thermal-balance-reader",2720,200,true), N("charts","utility.energy-charts",2720,470,true),
        },
        new[]
        {
            L("zone","Model","manager","Building Model"),
            L("zone","Model","window-manager","Building Model"), L("zone","Model","window-set","Building Model"), L("window-manager","Selected Windows","window-set","Windows"), L("window-set","Window Set","window-override","Target"),
            L("overhang","Shading Element","fixed","Elements"), L("fixed","Fixed Shading","window-override","Fixed Shading"), L("protection","Solar Protection","window-override","Solar Protection"),
            L("zone","Model","constructions","Building Model"), L("window","Window Construction","constructions","Window"), L("window-override","Window Override","constructions","Window Overrides"),
            L("zone","Model","model","Building Model"), L("constructions","Construction Context","model","Constructions"), L("climate","Climate","model","Climate"), L("manager","Assignment Plan","model","Assignment Plan"),
            L("model","EPB Model","calculate","Model"), L("calculate","Result","reader","Thermal Balance"), L("calculate","Result","charts","Result"),
        });

    private static EawWorkflowDefinition ExternalRaytracing() => new(
        "EXTERNAL_RAYTRACING", "External Raytracing",
        "Complete stable-ID external-solar task with Zone Manager Assignment Plan. Window-owned parametric shading is placed by Solar Geometry Exchange; the IVANCALC Solar Radiation component is discovered from its separately loaded GHA.",
        new[]
        {
            N("climate","phase721.climate",0,0), N("zone","utility.zone-generator",0,360), N("manager","stageg.zone-manager",390,180), N("window","stageb.window",390,1460),
            N("window-set","stageg.window-set",780,520), N("overhang","stageb.overhang",780,760), N("fixed","stageb.fixed-shading",1160,760), N("protection","stageb.solar-protection",780,1010), N("window-override","stageg.window-override",1540,720),
            N("constructions","stageb.construction-set",1540,1120), N("model","phase722.epb-model",1960,360), N("exchange","eaw.physics.solar-geometry-exchange",1960,720),
            N("external-solar","external.ivancalc-solar-radiation",2390,720), N("solar","eaw.physics.solar-irradiation",2820,620),
            N("calculate","eaw.calculate.complete",3250,360), N("reader","utility.thermal-balance-reader",3650,160,true), N("charts","utility.energy-charts",3650,450,true),
        },
        new[]
        {
            L("zone","Model","manager","Building Model"),
            L("zone","Model","window-set","Building Model"), L("window-set","Window Set","window-override","Target"),
            L("overhang","Shading Element","fixed","Elements"), L("fixed","Fixed Shading","window-override","Fixed Shading"), L("protection","Solar Protection","window-override","Solar Protection"),
            L("zone","Model","constructions","Building Model"), L("window","Window Construction","constructions","Window"), L("window-override","Window Override","constructions","Window Overrides"),
            L("zone","Model","model","Building Model"), L("constructions","Construction Context","model","Constructions"), L("climate","Climate","model","Climate"), L("manager","Assignment Plan","model","Assignment Plan"),
            L("zone","Model","exchange","Building Model"), L("zone","SolarTargets","exchange","Solar Targets"), L("constructions","Construction Context","exchange","Construction Context"),
            L("exchange","Targets","external-solar","targets"), L("exchange","Context","external-solar","context"),
            L("model","EPB Model","solar","Model"), L("exchange","Manifest","solar","Manifest"), L("external-solar","results","solar","External Results"),
            L("model","EPB Model","calculate","Model"), L("solar","Solar Irradiation","calculate","Solar Irradiation"), L("calculate","Result","reader","Thermal Balance"), L("calculate","Result","charts","Result"),
        });

    private static EawWorkflowDefinition AdaptiveEnvelope() => new(
        "ADAPTIVE_ENVELOPE", "Adaptive Envelope",
        "Hourly ISO 52016-3 task with Zone Manager Assignment Plan: source-backed Adaptive State Override → Adaptive Product → Control Strategy → Adaptive Control → canonical Calculate.",
        new[]
        {
            N("climate","phase721.climate",0,0), N("zone","utility.zone-generator",0,360), N("manager","stageg.zone-manager",390,180), N("window","stageb.window",390,1330), N("constructions","stageb.construction-set",800,980), N("model","phase722.epb-model",1200,430),
            N("states","adaptive.states",1200,760), N("product","adaptive.product",1600,760), N("strategy","adaptive.strategy",1990,760), N("control","adaptive.control",2380,760),
            N("calculate","eaw.calculate.complete",2380,430), N("reader","utility.thermal-balance-reader",2780,210,true), N("charts","utility.energy-charts",2780,500,true),
        },
        new[]
        {
            L("zone","Model","manager","Building Model"),
            L("zone","Model","constructions","Building Model"), L("window","Window Construction","constructions","Window"),
            L("zone","Model","model","Building Model"), L("constructions","Construction Context","model","Constructions"), L("climate","Climate","model","Climate"), L("manager","Assignment Plan","model","Assignment Plan"),
            L("states","Adaptive State Catalog","product","Physical States"), L("product","Adaptive Product","strategy","Adaptive Product"), L("product","Adaptive Product","control","Adaptive Product"), L("strategy","Adaptive Settings","control","Adaptive Settings"),
            L("model","EPB Model","calculate","Model"), L("control","Adaptive Control","calculate","Adaptive Control"), L("calculate","Result","reader","Thermal Balance"), L("calculate","Result","charts","Result"),
        });

    private static EawWorkflowDefinition EnvelopeQa() => new(
        "ENVELOPE_QA", "Envelope QA",
        "Full layer-based BESTEST envelope authoring example + stable-ID opaque override + soil/ground override → Construction Set U/κ/ψ/χ viewport QA and ISO 52016 node audit.",
        new[]
        {
            N("zone","utility.zone-generator",0,440),
            N("w-l1","eaw.geometry.material-layer",390,0), N("w-l2","eaw.geometry.material-layer",390,180), N("w-l3","eaw.geometry.material-layer",390,360), N("wall","stageb.opaque",820,180),
            N("r-l1","eaw.geometry.material-layer",390,600), N("r-l2","eaw.geometry.material-layer",390,780), N("r-l3","eaw.geometry.material-layer",390,960), N("roof","stageb.opaque",820,780),
            N("f-l1","eaw.geometry.material-layer",390,1200), N("f-l2","eaw.geometry.material-layer",390,1380), N("floor","stageb.opaque",820,1290),
            N("window","stageb.window",820,1510),
            N("alt-opaque","stageb.opaque",1220,120), N("opaque-manager","stageg.opaque-manager",1220,420), N("opaque-override","stageg.opaque-override",1600,420),
            N("soil","phase721.soil",1220,900), N("ground","phase721.ground-override",1600,900), N("constructions","stageb.construction-set",2020,620,true),
        },
        new[]
        {
            L("w-l1","Layer","wall","Layers"), L("w-l2","Layer","wall","Layers"), L("w-l3","Layer","wall","Layers"),
            L("r-l1","Layer","roof","Layers"), L("r-l2","Layer","roof","Layers"), L("r-l3","Layer","roof","Layers"),
            L("f-l1","Layer","floor","Layers"), L("f-l2","Layer","floor","Layers"),
            L("w-l1","Layer","alt-opaque","Layers"), L("w-l2","Layer","alt-opaque","Layers"), L("w-l3","Layer","alt-opaque","Layers"),
            L("zone","Model","opaque-manager","Building Model"), L("opaque-manager","Selected Set","opaque-override","Target"), L("alt-opaque","Opaque Construction","opaque-override","Opaque Construction"),
            L("soil","Soil","ground","Soil"), L("zone","Model","constructions","Building Model"), L("wall","Opaque Construction","constructions","External Wall"), L("roof","Opaque Construction","constructions","Roof"), L("floor","Opaque Construction","constructions","Ground Floor"), L("window","Window Construction","constructions","Window"),
            L("ground","Ground Override","constructions","Ground Override"), L("opaque-override","Opaque Override","constructions","Opaque Overrides"),
        });

    private static bool ReachesTerminal(string start, IReadOnlyDictionary<string, string[]> outgoing, IReadOnlySet<string> terminals)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal); var stack = new Stack<string>(); stack.Push(start);
        while (stack.Count > 0)
        {
            var current = stack.Pop(); if (!seen.Add(current)) continue; if (terminals.Contains(current)) return true;
            if (outgoing.TryGetValue(current, out var next)) foreach (var n in next) stack.Push(n);
        }
        return false;
    }

    private static IGH_Param Param(IList<IGH_Param> parameters, string requested, string role)
    {
        var p = parameters.FirstOrDefault(x => string.Equals(x.Name, requested, StringComparison.OrdinalIgnoreCase))
            ?? parameters.FirstOrDefault(x => string.Equals(x.NickName, requested, StringComparison.OrdinalIgnoreCase));
        if (p is not null) return p;
        throw new InvalidOperationException($"Cannot resolve {role} '{requested}'. Available: {string.Join(", ", parameters.Select(x => $"{x.Name}/{x.NickName}"))}.");
    }

    private static void ConfigureNodeDefaults(GH_Document document, string workflowId, string key, GH_Component component, PointF origin)
    {
#if !GRASSHOPPER_STUBS
        if (component is ClimateComponent climate && workflowId is "HOURLY_BUILDING_SIMULATION" or "SOLAR_SHADING" or "EXTERNAL_RAYTRACING" or "ADAPTIVE_ENVELOPE")
        {
            var i = DynamicInputs.IndexOf(climate, "Mode");
            if (i >= 0) EawCanvasControlFactory.EnsureValueList(document, climate, i, "Climate Mode", new[]
            {
                new EawValueListItemSpec("AT normative — reference + site", "\"AT_NORMATIVE\"", false),
                new EawValueListItemSpec("Hourly weather — EPW", "\"HOURLY_EPW\"", true),
            }, new PointF((climate.Attributes?.Pivot.X ?? origin.X) - 265, (climate.Attributes?.Pivot.Y ?? origin.Y) + 8));
        }
        if (workflowId == "ENVELOPE_QA" && component is EawGeometryMaterialLayerComponent layer && BestestLayer(key) is { } b)
        {
            var pivot=layer.Attributes?.Pivot ?? origin;
            EawCanvasControlFactory.EnsureTextPanel(document,layer,0,"Material",b.Name,new PointF(pivot.X-265,pivot.Y+8));
            EawCanvasControlFactory.EnsureNumberSlider(document,layer,1,"Thickness",0,1.2,b.Thickness,4,new PointF(pivot.X-265,pivot.Y+40));
            EawCanvasControlFactory.EnsureNumberSlider(document,layer,2,"Lambda",0.01,2.0,b.Lambda,3,new PointF(pivot.X-265,pivot.Y+72));
            EawCanvasControlFactory.EnsureNumberSlider(document,layer,3,"Density",0,3000,b.Density,0,new PointF(pivot.X-265,pivot.Y+104));
            EawCanvasControlFactory.EnsureNumberSlider(document,layer,4,"Specific heat",0,2000,b.HeatCapacity,0,new PointF(pivot.X-265,pivot.Y+136));
        }
        if (workflowId == "ENVELOPE_QA" && component is OpaqueConstructionComponent opaque)
        {
            var pivot=opaque.Attributes?.Pivot ?? origin;
            var name=key switch{"wall"=>"BESTEST 600 lightweight wall","roof"=>"BESTEST 600 lightweight roof","floor"=>"BESTEST 600 lightweight floor","alt-opaque"=>"BESTEST wall · declared-U override",_=>"Opaque Construction"};
            EawCanvasControlFactory.EnsureTextPanel(document,opaque,0,"Name",name,new PointF(pivot.X-265,pivot.Y+8));
            var mass=key=="floor"?"I":"D";
            EawCanvasControlFactory.EnsureValueList(document,opaque,4,"Mass Distribution",new[]{new EawValueListItemSpec(mass,$"\"{mass}\"",true)},new PointF(pivot.X-265,pivot.Y+136));
            if(key=="alt-opaque") EawCanvasControlFactory.EnsureNumberSlider(document,opaque,2,"Declared U override",0.10,1.0,0.35,2,new PointF(pivot.X-265,pivot.Y+72));
        }
        if(workflowId=="AT2025_ENERGIEAUSWEIS" && key=="protection" && component is SolarProtectionComponent protection)
        {
            var pivot=protection.Attributes?.Pivot ?? origin;
            // Repair18 Repair1: standard workflow must not replace the component's canonical authoring lists
            // with a reduced preset subset. It only changes the selected defaults.
            EawCanvasControlFactory.EnsureValueList(document,protection,0,"Protection Type",SolarProtectionComponent.ProtectionTypeItems("EXTERNAL_SHUTTER"),new PointF(pivot.X-310,pivot.Y+8));
            EawCanvasControlFactory.EnsureValueList(document,protection,1,"Monthly Control",SolarProtectionComponent.MonthlyControlItems("AUTOMATIC"),new PointF(pivot.X-310,pivot.Y+40));
            EawCanvasControlFactory.EnsureValueList(document,protection,3,"Reflection Class",SolarProtectionComponent.ReflectionClassItems(1),new PointF(pivot.X-310,pivot.Y+72));
            EawCanvasControlFactory.EnsureValueList(document,protection,5,"Hourly Control",SolarProtectionComponent.HourlyControlItems("ISO_REFERENCE_IRRADIANCE"),new PointF(pivot.X-310,pivot.Y+104));
        }
        if (component is EawCalculateCompleteComponent calculate)
            EawCanvasControlFactory.ScheduleBooleanToggle(document, calculate, 1, "Run", false);
        if (component is EawResultExportV3Component export)
        {
            // The two real wires (Result and source EPB Model) are supplied by
            // the workflow graph. Do not create a Trace Settings component or
            // start an export until the user explicitly enables Run.
            var pivot = export.Attributes?.Pivot ?? origin;
            var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "EPB_Rhino_Exports", "eaw-evidence-bundle.zip");
            EawCanvasControlFactory.EnsureTextPanel(document, export, 4, "ZIP Path", path,
                new PointF(pivot.X - 300, pivot.Y + 105));
        }
        if (component is EawSolarIrradiationComponent solar)
        {
            var external = workflowId == "EXTERNAL_RAYTRACING";
            EawCanvasControlFactory.EnsureValueList(document, solar, 1, "Solar Method", new[]
            {
                new EawValueListItemSpec("ISO 52010", "\"ISO 52010\"", !external),
                new EawValueListItemSpec("External Raytracing", "\"External Raytracing\"", external),
            }, new PointF((solar.Attributes?.Pivot.X ?? origin.X) - 265, (solar.Attributes?.Pivot.Y ?? origin.Y) + 40));
        }
        if(workflowId is "EXTERNAL_RAYTRACING" or "SOLAR_SHADING" && key=="window-set" && component is WindowSetComponent windowSet)
        {
            var pivot=windowSet.Attributes?.Pivot ?? origin;
            EawCanvasControlFactory.EnsureTextPanel(document,windowSet,1,"Window Set Name","All Solar Windows",new PointF(pivot.X-265,pivot.Y+40));
        }
        if(workflowId=="EXTERNAL_RAYTRACING" && key=="external-solar")
        {
            var pivot=component.Attributes?.Pivot ?? origin;
            var run=InputIndex(component,"run"); if(run>=0)EawCanvasControlFactory.ScheduleBooleanToggle(document,component,run,"Run Solar Radiation",false);
            var mode=InputIndex(component,"mode"); if(mode>=0)EawCanvasControlFactory.EnsureValueList(document,component,mode,"Solar Radiation Mode",new[]{new EawValueListItemSpec("Exact","\"Exact\"",true),new EawValueListItemSpec("Monthly","\"Monthly\"",false)},new PointF(pivot.X-265,pivot.Y+40));
            var output=InputIndex(component,"outputMode"); if(output>=0)EawCanvasControlFactory.EnsureValueList(document,component,output,"Solar Radiation Output",new[]{new EawValueListItemSpec("Hourly","\"Hourly\"",true),new EawValueListItemSpec("Summary","\"Summary\"",false)},new PointF(pivot.X-265,pivot.Y+72));
        }

#endif
    }

    private static int InputIndex(GH_Component component,string name) => InputIndexOrMinusOne(component,name);

    private static readonly Guid ExternalSolarRadiationComponentGuid=new("8f1489ea-3e07-4eba-bc05-b614ea3de206");

    private static GH_Component CreateExternalSolarRadiationComponent()
    {
#if !GRASSHOPPER_STUBS
        try
        {
            if(global::Grasshopper.Instances.ComponentServer.EmitObject(ExternalSolarRadiationComponentGuid) is GH_Component component)
            {
                var inputs=component.Params.Input.Select(x=>x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var outputs=component.Params.Output.Select(x=>x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
                if(inputs.Contains("epw")&&inputs.Contains("targets")&&inputs.Contains("context")&&inputs.Contains("run")&&inputs.Contains("mode")&&inputs.Contains("outputMode")&&outputs.Contains("results"))return component;
                return new ExternalSolarRadiationMissingComponent("Loaded component GUID was found, but its port contract no longer matches epw/targets/context/run/mode/outputMode → results.");
            }
        }
        catch(Exception ex){return new ExternalSolarRadiationMissingComponent("Runtime discovery failed: "+ex.Message);}
        return new ExternalSolarRadiationMissingComponent("IVANCALC.SolarRadiation.Grasshopper is not loaded. Install/load the Solar Radiation GHA and recreate this workflow.");
#else
        return new ExternalSolarRadiationMissingComponent("Strict-stub build: external Grasshopper libraries are discovered only in Rhino/Grasshopper runtime.");
#endif
    }

#if !GRASSHOPPER_STUBS
    private static void ScheduleSharedExternalSolarEpw(GH_Document document,GH_Component climate,GH_Component externalSolar,int attempt=0)
    {
        if(attempt>12)return;
        document.ScheduleSolution(5,_=>
        {
            var climateEpw=InputIndexOrMinusOne(climate,"EPW");var externalEpw=InputIndexOrMinusOne(externalSolar,"epw");
            if(externalEpw<0)return;
            if(climateEpw<0){ScheduleSharedExternalSolarEpw(document,climate,externalSolar,attempt+1);return;}
            var climateInput=climate.Params.Input[climateEpw];var externalInput=externalSolar.Params.Input[externalEpw];
            if(climateInput.Sources.Count==0)
            {
                EawCanvasControlFactory.ScheduleFilePath(document,climate,climateEpw,"EPW Path");
                ScheduleSharedExternalSolarEpw(document,climate,externalSolar,attempt+1);return;
            }
            if(externalInput.Sources.Count==0)externalInput.AddSource(climateInput.Sources[0]);
        });
    }
#endif
    private static int InputIndexOrMinusOne(GH_Component component,string name)
    {
        for(var i=0;i<component.Params.Input.Count;i++)if(string.Equals(component.Params.Input[i].Name,name,StringComparison.OrdinalIgnoreCase)||string.Equals(component.Params.Input[i].NickName,name,StringComparison.OrdinalIgnoreCase))return i;
        return -1;
    }

    private sealed record BestestLayerSpec(string Name,double Thickness,double Lambda,double Density,double HeatCapacity);
    private static BestestLayerSpec? BestestLayer(string key)=>key switch
    {
        "w-l1"=>new("Plasterboard",0.012,0.160,950,840),
        "w-l2"=>new("Fiberglass quilt",0.066,0.040,12,840),
        "w-l3"=>new("Wood siding",0.009,0.140,530,900),
        "r-l1"=>new("Plasterboard",0.010,0.160,950,840),
        "r-l2"=>new("Fiberglass quilt",0.1118,0.040,12,840),
        "r-l3"=>new("Roofdeck",0.019,0.140,530,900),
        "f-l1"=>new("Timber flooring",0.025,0.140,650,1200),
        "f-l2"=>new("BESTEST decoupling insulation",1.003,0.040,0,0),
        _=>null
    };

    private static string Normalize(string value) => new(value.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    private static GH_Component CreateComponent(string id)
    {
        if (EawCanonicalComponentRegistry.ComponentTypes.TryGetValue(id, out var type))
            return Activator.CreateInstance(type) as GH_Component ?? throw new InvalidOperationException($"Cannot instantiate '{id}'.");
        return id switch
        {
            "utility.building-physics" => new BuildingPhysicsPresetComponent(),
            "utility.physics-override" => new PhysicsOverrideComponent(),
            "utility.energy-charts" => new EnergyChartsComponent(),
            "utility.energy-view-settings" => new EnergyViewSettingsComponent(),
            "utility.energy-3d-viewer" => new Energy3DViewerComponent(),
            "utility.thermal-balance-reader" => new ThermalBalanceResultsComponent(),
            "phase722.epb-model" => new EpbModelComponent(),
            "phase721.climate" => new ClimateComponent(),
            "phase721.soil" => new SoilComponent(),
            "phase721.ground-override" => new GroundOverrideComponent(),
            "stageb.indoor" => new IndoorConditionsComponent(),
            "stageb.opaque" => new OpaqueConstructionComponent(),
            "stageb.window" => new WindowConstructionComponent(),
            "stageb.construction-set" => new ConstructionSetComponent(),
            "stageb.overhang" => new OverhangComponent(),
            "stageb.fixed-shading" => new FixedShadingComponent(),
            "stageb.solar-protection" => new SolarProtectionComponent(),
            "eaw.result.export.v3" => new EawResultExportV3Component(),
            "h5050.production-report" => new H5050ProductionReportComponent(),
            "stageg.zone-manager" => new ZoneManagerComponent(),
            "stageg.zone-override" => new ZoneOverrideComponent(),
            "stageg.zone-assignments" => new ZoneAssignmentsComponent(),
            "stageg.window-manager" => new WindowManagerComponent(),
            "stageg.window-set" => new WindowSetComponent(),
            "stageg.window-override" => new WindowOverrideComponent(),
            "stageg.opaque-manager" => new OpaqueManagerComponent(),
            "stageg.opaque-override" => new OpaqueOverrideComponent(),
            "staged.pv" => new PhotovoltaicComponent(),
            "staged.solar-thermal" => new SolarThermalComponent(),
            "adaptive.states" => new AdaptiveEnvelopeStatesComponent(),
            "adaptive.product" => new AdaptiveProductComponent(),
            "adaptive.strategy" => new AdaptiveControlStrategyComponent(),
            "adaptive.control" => new AdaptiveControlComponent(),
            "external.ivancalc-solar-radiation" => CreateExternalSolarRadiationComponent(),
#if !GRASSHOPPER_STUBS
            "utility.zone-generator" => new ZoneGeneratorComponent(),
#else
            "utility.zone-generator" => new ZoneGeneratorWorkflowStubComponent(),
#endif
            _ => throw new InvalidOperationException($"Workflow component '{id}' is not registered."),
        };
    }
}

internal sealed class ExternalSolarRadiationMissingComponent : GH_Component
{
    private readonly string _reason;
    public ExternalSolarRadiationMissingComponent(string reason) : base(
        "IVANCALC Solar Radiation · missing",
        "Solar Radiation missing",
        "Runtime placeholder used only when the separate IVANCALC.SolarRadiation.Grasshopper GHA cannot be discovered. Recreate EXTERNAL_RAYTRACING after loading that library.",
        "EAW","03 Building Physics") => _reason=reason;
    public override Guid ComponentGuid => new("c49922a5-719f-51a4-95cb-b2d9805b90b5");
    public override GH_Exposure Exposure => GH_Exposure.secondary;
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        var i=p.AddTextParameter("epw","epw","Shared EPW path.",GH_ParamAccess.item);p[i].Optional=true;
        i=p.AddGenericParameter("targets","targets","Solar Geometry Exchange targets.",GH_ParamAccess.list);p[i].Optional=true;
        i=p.AddGenericParameter("context","context","Solar Geometry Exchange context.",GH_ParamAccess.list);p[i].Optional=true;
        i=p.AddBooleanParameter("run","run","External solver run toggle.",GH_ParamAccess.item);p[i].Optional=true;
        i=p.AddTextParameter("mode","mode","Exact/Monthly external solver mode.",GH_ParamAccess.item);p[i].Optional=true;
        i=p.AddTextParameter("outputMode","outputMode","Hourly output required for EPB exchange.",GH_ParamAccess.item);p[i].Optional=true;
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("results","results","Unavailable until the external Solar Radiation GHA is loaded.",GH_ParamAccess.item);
        p.AddTextParameter("report","report","Discovery failure reason.",GH_ParamAccess.item);
    }
    protected override void SolveInstance(IGH_DataAccess da)
    {
        AddRuntimeMessage(GH_RuntimeMessageLevel.Error,_reason);
        da.SetData(1,"External Solar Radiation component unavailable: "+_reason);
    }
}

#if GRASSHOPPER_STUBS
internal sealed class ZoneGeneratorWorkflowStubComponent : GH_Component
{
    public ZoneGeneratorWorkflowStubComponent() : base("Zone Generator", "Zones", "Stub-only workflow shape for Rhino-dependent Zone Generator.", "EAW", "02 Geometry") { }
    public override Guid ComponentGuid => new("A37A4E9A-AB61-4D9F-9BB1-2E183C06F6D3");
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Buildings","Buildings","",GH_ParamAccess.list); p.AddTextParameter("BuildingKeys","BuildingKeys","",GH_ParamAccess.list);
        p.AddGenericParameter("Zones","Zones","",GH_ParamAccess.list); p.AddTextParameter("ZoneKeys","ZoneKeys","",GH_ParamAccess.list);
        p.AddTextParameter("ZoneMode","ZoneMode","",GH_ParamAccess.item); p.AddNumberParameter("StoreyHeights","StoreyHeights","",GH_ParamAccess.list);
        p.AddNumberParameter("GroundElevation","GroundElevation","",GH_ParamAccess.item); p.AddGenericParameter("ManualWindows","ManualWindows","",GH_ParamAccess.list);
        p.AddTextParameter("WindowMode","WindowMode","",GH_ParamAccess.item); p.AddNumberParameter("GlazingRatio","GlazingRatio","",GH_ParamAccess.item);
        p.AddNumberParameter("WallMinTilt","WallMinTilt","",GH_ParamAccess.item); p.AddNumberParameter("OrientationValues","OrientationValues","",GH_ParamAccess.list);
        p.AddNumberParameter("NorthAngle","NorthAngle","",GH_ParamAccess.item); p.AddNumberParameter("MinZoneHeight","MinZoneHeight","",GH_ParamAccess.item);
        p.AddNumberParameter("MaxTopExtension","MaxTopExtension","",GH_ParamAccess.item); p.AddNumberParameter("AdjacencyGap","AdjacencyGap","",GH_ParamAccess.item);
        p.AddTextParameter("PreviewMode","PreviewMode","",GH_ParamAccess.item); p.AddTextParameter("LabelMode","LabelMode","",GH_ParamAccess.item); p.AddBooleanParameter("Run","Run","",GH_ParamAccess.item);
        for(var i=0;i<19;i++) p[i].Optional=true;
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Model","Model","",GH_ParamAccess.item); p.AddBrepParameter("Buildings","Buildings","",GH_ParamAccess.list);
        p.AddBrepParameter("Zones","Zones","",GH_ParamAccess.list); p.AddBrepParameter("Outdoor","Outdoor","",GH_ParamAccess.list);
        p.AddBrepParameter("AdjacentZones","AdjacentZones","",GH_ParamAccess.list); p.AddBrepParameter("AdjacentBuildings","AdjacentBuildings","",GH_ParamAccess.list);
        p.AddBrepParameter("Roof","Roof","",GH_ParamAccess.list); p.AddBrepParameter("Ground","Ground","",GH_ParamAccess.list); p.AddBrepParameter("Interior","Interior","",GH_ParamAccess.list);
        p.AddBrepParameter("Openings","Openings","",GH_ParamAccess.list); p.AddGenericParameter("SolarTargets","SolarTargets","",GH_ParamAccess.list);
        p.AddBrepParameter("Unzoned","Unzoned","",GH_ParamAccess.list); p.AddTextParameter("Report","Report","",GH_ParamAccess.item); p.AddTextParameter("Zone IDs","Zone IDs","",GH_ParamAccess.list);
        p.AddBrepParameter("Surface Geometry","Surface Geometry","",GH_ParamAccess.list); p.AddTextParameter("Surface IDs","Surface IDs","",GH_ParamAccess.list);
        p.AddGenericParameter("Zone Groups","Zone Groups","",GH_ParamAccess.list);
    }
    protected override void SolveInstance(IGH_DataAccess da) { }
}
#endif
