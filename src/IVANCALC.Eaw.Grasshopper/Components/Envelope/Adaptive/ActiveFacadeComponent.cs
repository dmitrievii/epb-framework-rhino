using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Iso52016Part3;
using IVANCALC.Epb.Iso52022;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>
/// Stage-E normal AVF authoring. Inputs describe the physical state/configuration only; qV, pressure,
/// cavity state and matrix heat terms are calculated by the native M2-8 owner at runtime.
/// </summary>
public sealed class ActiveFacadeComponent : GH_Component
{
    public ActiveFacadeComponent():base(
        "Active Facade","Active Facade",
        "Defines physical AVF state inputs. Airflow, pressure, cavity state and heat terms remain runtime results.",
        "EAW",UiNormalization.AdaptivePanel){}

    public override Guid ComponentGuid=>new("cb4650e1-77a6-56f9-a675-a8224807eb26");
    public override GH_Exposure Exposure => GH_Exposure.quarternary;

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Detailed State","State","Source-backed ISO 52016-3 Table-8 detailed state binding for the transparent element.",GH_ParamAccess.item);
        p.AddTextParameter("AVF Mode","Mode","AVF_BUF, AVF_IE, AVF_EI, AVF_II or AVF_EE.",GH_ParamAccess.item);
        p.AddTextParameter("Ventilation Type","Vent","AVF_NAT, AVF_HYB or AVF_MECH. HYB is currently unsupported by the native bridge.",GH_ParamAccess.item);
        p.AddGenericParameter("M2-8 Physical System","M2-8","Physical ISO 52022-3 single-gap system definition. Required for supported II/EE natural or mechanical ventilation; not required for AVF_BUF.",GH_ParamAccess.item);p[3].Optional=true;
        p.AddTextParameter("Position","Position","EXTERNAL, INTERNAL or BETWEEN_GLAZING for the ISO 52022 physical system.",GH_ParamAccess.item);p[4].Optional=true;
        p.AddTextParameter("Natural Opening Skin","Skin","Physical Table-9 opening skin labels, one per natural opening.",GH_ParamAccess.list);p[5].Optional=true;
        p.AddTextParameter("Natural Opening Location","Location","Physical opening location: bottom/top/left/right/hole semantics for the native Annex-E bridge.",GH_ParamAccess.list);p[6].Optional=true;
        p.AddNumberParameter("Natural Opening Area","A open","Physical opening area [m²], one per natural opening.",GH_ParamAccess.list);p[7].Optional=true;
        p.AddNumberParameter("Mechanical Air Flow","qV mech","Declared mechanical air-flow rate [m³/s]. Required for AVF_MECH in II/EE.",GH_ParamAccess.item);p[8].Optional=true;
        p.AddNumberParameter("Fan Specific Power","SFP","Optional auxiliary fan specific power [W/(m³/s)] for mechanical AVF. Default 0 if fan electricity is intentionally outside this AVF object.",GH_ParamAccess.item);p[9].Optional=true;
        p.AddTextParameter("Provenance Note","Source","Optional physical-system/source note. Calculated AVF quantities remain runtime outputs.",GH_ParamAccess.item);p[10].Optional=true;
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Active Facade State","Facade","Physical Iso52016Part3AvfStateBinding for AVF control/runtime.",GH_ParamAccess.item);
        p.AddTextParameter("Capability","Capability","Native AVF capability code for this physical configuration.",GH_ParamAccess.item);
        p.AddTextParameter("Report","Report","Physical authoring and M2-8 ownership summary; no resolved airflow/pressure/heat outputs are authored here.",GH_ParamAccess.item);
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document,this,1,"AVF Mode",new[]{
            new EawValueListItemSpec("Buffer","\"AVF_BUF\"",true),
            new EawValueListItemSpec("Inside → Exterior","\"AVF_IE\"",false),
            new EawValueListItemSpec("Exterior → Inside","\"AVF_EI\"",false),
            new EawValueListItemSpec("Internal circulation","\"AVF_II\"",false),
            new EawValueListItemSpec("External circulation","\"AVF_EE\"",false)});
        EawCanvasControlFactory.ScheduleValueList(document,this,2,"Ventilation Type",new[]{
            new EawValueListItemSpec("Mechanical","\"AVF_MECH\"",true),
            new EawValueListItemSpec("Natural","\"AVF_NAT\"",false),
            new EawValueListItemSpec("Hybrid (unsupported)","\"AVF_HYB\"",false)});
        EawCanvasControlFactory.ScheduleValueList(document,this,4,"Position",new[]{
            new EawValueListItemSpec("External","\"EXTERNAL\"",true),
            new EawValueListItemSpec("Internal","\"INTERNAL\"",false),
            new EawValueListItemSpec("Between glazing","\"BETWEEN_GLAZING\"",false)});
        UiNormalization.ApplyActiveFacadeVisibility(this,"AVF_BUF","AVF_MECH");
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var detailed=Unwrap(EawDataAccess.Object(da,0)) as Iso52016Part3DetailedAdaptiveStateBinding
            ??throw new ArgumentException("Detailed State must be an Iso52016Part3DetailedAdaptiveStateBinding.");
        detailed.Validate();
        var mode=Iso52016Part3AvfControlPlan.CanonicalMode(EawDataAccess.Text(da,1,"AVF_BUF"));
        var selectedVent=EawDataAccess.Text(da,2,"AVF_MECH").Trim().ToUpperInvariant();
        UiNormalization.ApplyActiveFacadeVisibility(this,mode,selectedVent);
        var system=Unwrap(EawDataAccess.Object(da,3)) as Iso52022SystemDefinition;
        var capability=Iso52016Part3AvfNativeCapability.Evaluate(mode,selectedVent,system);
        if(!capability.IsSupported)throw new NotSupportedException($"{capability.Code}: {capability.Description}");

        var skins=Strings(da,5);var locations=Strings(da,6);var areas=EawDataAccess.NumberList(da,7);
        if(skins.Count!=locations.Count||skins.Count!=areas.Count)throw new ArgumentException("Natural Opening Skin/Location/Area lists must have equal length.");
        var openings=skins.Count==0?null:Enumerable.Range(0,skins.Count).Select(i=>new Iso52016Part3NaturalVentOpening(skins[i],locations[i],areas[i])).ToArray();
        var mechanical=EawDataAccess.NullableNumber(da,8);
        var fanSpecificPower=EawDataAccess.Number(da,9,0);
        if(fanSpecificPower<0||!double.IsFinite(fanSpecificPower))throw new ArgumentOutOfRangeException("Fan Specific Power");

        string vent;Iso52016Part3Table9VentilationStateInput ventilation;IIso52016Part3AvfPhysicsProvider provider;
        if(mode=="AVF_BUF")
        {
            // Table 10 defines AVF_BUF as no cavity ventilation. The typed Table-9/11 storage still requires one
            // ventilation type and one ventilation datum, so the compatibility representation is AVF_MECH with qV=0.
            // This is not a calculated flow value and cannot make the buffer state ventilated.
            vent="AVF_MECH";
            ventilation=new($"{detailed.ElementId}:AVF_BUF",null,0);
            provider=new Iso52016Part3BufferAvfPhysicsProvider();
        }
        else
        {
            vent=selectedVent;
            if(vent=="AVF_NAT")
            {
                if(openings is null||openings.Length==0)throw new ArgumentException("AVF_NAT requires physical natural-opening geometry.");
                if(mechanical is not null)throw new ArgumentException("Normal AVF_NAT authoring does not accept a mechanical airflow; select HYB explicitly (currently unsupported) if both mechanisms are intended.");
            }
            else if(vent=="AVF_MECH")
            {
                if(mechanical is null||!(mechanical.Value>0))throw new ArgumentException("AVF_MECH II/EE requires Mechanical Air Flow > 0 m³/s.");
                if(openings is {Length:>0})throw new ArgumentException("Normal AVF_MECH authoring does not accept natural openings; select HYB explicitly (currently unsupported) if both mechanisms are intended.");
            }
            ventilation=new($"{detailed.ElementId}:{mode}:{vent}",openings,mechanical);
            var position=ParsePosition(EawDataAccess.Text(da,4,"EXTERNAL"));
            provider=new Iso52016Part3Iso52022AvfPhysicsProvider(system!,position,fanSpecificPower);
        }

        var binding=new Iso52016Part3AvfStateBinding(detailed.ElementId,mode,vent,ventilation,detailed,provider);
        binding.Validate();
        var source=EawDataAccess.Text(da,10,string.Empty);
        da.SetData(0,binding);
        da.SetData(1,capability.Code);
        da.SetData(2,$"Active Facade: element={detailed.ElementId}; mode={mode}; ventilation={vent}; capability={capability.Code}; M2-8 owner={provider.ProviderId}; calculated qV/pressure/cavity/heat terms=RUNTIME_ONLY; wind-pressure={(capability.ResolvesWindPressure?"resolved":"not claimed")}; source={(string.IsNullOrWhiteSpace(source)?"not declared":source)}.");
    }

    private static EpbSolarProtectionPosition ParsePosition(string value)=>value.Trim().ToUpperInvariant() switch
    {
        "EXTERNAL"=>EpbSolarProtectionPosition.External,
        "INTERNAL"=>EpbSolarProtectionPosition.Internal,
        "BETWEEN_GLAZING" or "BETWEEN_GLASS"=>EpbSolarProtectionPosition.BetweenGlazing,
        _=>throw new ArgumentException("Position must be EXTERNAL, INTERNAL or BETWEEN_GLAZING.")
    };
    private static IReadOnlyList<string> Strings(IGH_DataAccess da,int index){var x=new List<string>();da.GetDataList(index,x);return x;}
    private static object? Unwrap(object? value){object? current=value;for(var i=0;i<5&&current is not null;i++){if(current is IGH_Goo goo){var next=goo.ScriptVariable();if(next is not null&&!ReferenceEquals(next,current)){current=next;continue;}}break;}return current;}
}
