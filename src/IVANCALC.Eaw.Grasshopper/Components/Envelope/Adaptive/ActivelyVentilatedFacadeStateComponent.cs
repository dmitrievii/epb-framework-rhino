using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Iso52016Part3;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>Validation/compatibility surface for one already-resolved ISO 52016-3 AVF physical mode binding. Airflow/pressure/cavity physics are supplied by an M2-8 owner, not invented by this component.</summary>
public sealed class ActivelyVentilatedFacadeStateComponent : GH_Component
{
    public ActivelyVentilatedFacadeStateComponent():base(
        "AVF State — Validation","AVF State",
        "Builds one ISO 52016-3 Tables 9-11 AVF physical-mode binding around a detailed Table-8 state. Resolved qV, node/zone heat terms and pressure/cavity diagnostics must come from a documented M2-8 physics owner; this component does not calculate wind pressure, buoyancy or cavity airflow.",
        "EAW",UiNormalization.AdaptivePanel){}

    public override Guid ComponentGuid=>new("A719B7E3-9E4C-4B7F-9C49-719000000001");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Validation-only AVF state; production authoring uses Active Facade.

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Detailed State Binding","Detailed","Iso52016Part3DetailedAdaptiveStateBinding for the same transparent element.",GH_ParamAccess.item);
        p.AddTextParameter("AVF Mode","Mode","AVF_BUF, AVF_IE, AVF_EI, AVF_II or AVF_EE.",GH_ParamAccess.item);
        p.AddTextParameter("Ventilation Type","Vent","AVF_NAT, AVF_HYB or AVF_MECH.",GH_ParamAccess.item);
        p.AddTextParameter("Ventilation State Id","State Id","Table 9 ventilation-state identifier.",GH_ParamAccess.item);
        p.AddTextParameter("Natural Opening Skin","Skin","Table 9 natural-opening skin labels, one per opening.",GH_ParamAccess.list);p[4].Optional=true;
        p.AddTextParameter("Natural Opening Location","Location","Table 9 natural-opening location labels, one per opening.",GH_ParamAccess.list);p[5].Optional=true;
        p.AddNumberParameter("Natural Opening Area","A open","Table 9 natural-opening areas [m²], one per opening.",GH_ParamAccess.list);p[6].Optional=true;
        p.AddNumberParameter("Mechanical qV","qV mech","Table 9 prescribed mechanical air-flow rate [m³/s]. Required for AVF_MECH; also required with natural openings for AVF_HYB.",GH_ParamAccess.item);p[7].Optional=true;
        p.AddNumberParameter("Resolved qV","qV","Resolved M2-8 air-flow rate [m³/s]. AVF_BUF requires zero.",GH_ParamAccess.item);
        p.AddNumberParameter("Node Heat Flux","q node","Signed M2-8 heat-flux contribution [W/m²] for every detailed node.",GH_ParamAccess.list);
        p.AddNumberParameter("Zone Convective Heat Flux","q zone","Signed zone-convective M2-8 contribution [W/m²].",GH_ParamAccess.item);
        p.AddNumberParameter("Auxiliary Electric Power","P aux","AVF auxiliary electric power [W]. Reported separately from heating/cooling need.",GH_ParamAccess.item);p[11].Optional=true;
        p.AddNumberParameter("Cavity Temperature","T cav","Optional resolved cavity-air temperature [°C].",GH_ParamAccess.item);p[12].Optional=true;
        p.AddNumberParameter("Cavity Velocity","v cav","Optional resolved cavity-air velocity [m/s].",GH_ParamAccess.item);p[13].Optional=true;
        p.AddNumberParameter("Pressure Difference","dp","Optional resolved AVF pressure difference [Pa].",GH_ParamAccess.item);p[14].Optional=true;
        p.AddBooleanParameter("Buoyancy Resolved","Buoy","True only when the supplying M2-8 owner resolved buoyancy/stack effects.",GH_ParamAccess.item);p[15].Optional=true;
        p.AddBooleanParameter("Wind Pressure Resolved","Wind","True only when the supplying M2-8 owner resolved wind pressure.",GH_ParamAccess.item);p[16].Optional=true;
        p.AddBooleanParameter("Mechanical Flow Resolved","Mech","True when prescribed/mechanical airflow was resolved by the supplying owner.",GH_ParamAccess.item);p[17].Optional=true;
        p.AddTextParameter("Physics Provider Id","Provider","Documented M2-8/physics-provider identifier.",GH_ParamAccess.item);
        p.AddTextParameter("Provenance Note","Evidence","Optional short provenance note for the externally resolved AVF physics.",GH_ParamAccess.item);p[19].Optional=true;
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("AVF State Binding","Binding","Iso52016Part3AvfStateBinding for AVF Control.",GH_ParamAccess.item);
        p.AddTextParameter("Report","Report","AVF mode/ventilation/physics-owner summary.",GH_ParamAccess.item);
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document,this,1,"AVF Mode",new[]{
            new EawValueListItemSpec("Buffer","\"AVF_BUF\"",true),new EawValueListItemSpec("Inside → Exterior","\"AVF_IE\"",false),new EawValueListItemSpec("Exterior → Inside","\"AVF_EI\"",false),new EawValueListItemSpec("Internal circulation","\"AVF_II\"",false),new EawValueListItemSpec("External circulation","\"AVF_EE\"",false)});
        EawCanvasControlFactory.ScheduleValueList(document,this,2,"Ventilation Type",new[]{
            new EawValueListItemSpec("Natural","\"AVF_NAT\"",true),new EawValueListItemSpec("Hybrid","\"AVF_HYB\"",false),new EawValueListItemSpec("Mechanical","\"AVF_MECH\"",false)});
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var detailed=Unwrap(EawDataAccess.Object(da,0)) as Iso52016Part3DetailedAdaptiveStateBinding??throw new ArgumentException("Detailed State Binding is required.");
        var mode=Iso52016Part3AvfControlPlan.CanonicalMode(EawDataAccess.Text(da,1,string.Empty));
        var vent=EawDataAccess.Text(da,2,string.Empty).Trim().ToUpperInvariant();
        var stateId=EawDataAccess.Text(da,3,string.Empty);
        var skins=Strings(da,4);var locations=Strings(da,5);var areas=EawDataAccess.NumberList(da,6);
        if(skins.Count!=locations.Count||skins.Count!=areas.Count)throw new ArgumentException("Natural Opening Skin/Location/Area lists must have equal length.");
        var openings=skins.Count==0?null:Enumerable.Range(0,skins.Count).Select(i=>new Iso52016Part3NaturalVentOpening(skins[i],locations[i],areas[i])).ToArray();
        var ventilation=new Iso52016Part3Table9VentilationStateInput(stateId,openings,EawDataAccess.NullableNumber(da,7));
        var nodeHeat=EawDataAccess.NumberList(da,9);var qv=EawDataAccess.Number(da,8,0);var zone=EawDataAccess.Number(da,10,0);var aux=EawDataAccess.Number(da,11,0);
        var providerId=EawDataAccess.Text(da,18,string.Empty);if(string.IsNullOrWhiteSpace(providerId))throw new ArgumentException("Physics Provider Id is required.");
        var physics=new Iso52016Part3AvfPhysicsResult(qv,nodeHeat,zone,aux,EawDataAccess.NullableNumber(da,12),EawDataAccess.NullableNumber(da,13),EawDataAccess.NullableNumber(da,14),EawDataAccess.Boolean(da,15,false),EawDataAccess.Boolean(da,16,false),EawDataAccess.Boolean(da,17,false),EawDataAccess.Text(da,19,string.Empty));
        var provider=new Iso52016Part3FixedAvfPhysicsProvider(providerId,physics);var binding=new Iso52016Part3AvfStateBinding(detailed.ElementId,mode,vent,ventilation,detailed,provider);binding.Validate();physics.Validate(detailed.PropertyProvider.NumberOfNodes,mode);
        da.SetData(0,binding);da.SetData(1,$"ISO 52016-3 AVF state: element={detailed.ElementId}; mode={mode}; ventilation={vent}; qV={qv:0.######} m³/s; nodes={nodeHeat.Count}; M2-8 owner={providerId}.");
    }

    private static IReadOnlyList<string> Strings(IGH_DataAccess da,int index){var x=new List<string>();da.GetDataList(index,x);return x;}
    private static object? Unwrap(object? value){object? current=value;for(var i=0;i<5&&current is not null;i++){if(current is IGH_Goo goo){var next=goo.ScriptVariable();if(next is not null&&!ReferenceEquals(next,current)){current=next;continue;}}break;}return current;}
}
