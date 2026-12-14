using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Iso52016Part3;

namespace IVANCALC.Eaw.Grasshopper.Components;

public sealed class AdaptiveControlSettingsComponent : GH_Component
{
    public AdaptiveControlSettingsComponent():base("Adaptive Settings Override","Settings Override","Advanced ISO 52016-3 control configuration. CNTRL_INTEGR remains fail-closed; SIMPLIFIED and DETAILED multi-node ISO 52016-3 routes are available for hourly ISO52016.","EAW",UiNormalization.AdaptivePanel){}
    public override Guid ComponentGuid=>new("802B1DD7-8A48-4807-9035-84B141170756"); public override GH_Exposure Exposure => GH_Exposure.tertiary;
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddTextParameter("Control Type","Control","PASSIVE, MANUAL, MOTORIZED, AUTOMATIC or INTEGRATED.",GH_ParamAccess.item);
        p.AddTextParameter("Element Family","Family","ROLLER_CHROMOGENIC or VENETIAN.",GH_ParamAccess.item);
        p.AddTextParameter("Space Category","Space","RESIDENTIAL or OFFICE.",GH_ParamAccess.item);
        p.AddTextParameter("Annex C Scenario","Scenario","Scenario id from Table C.1, e.g. ExVen-AUT-OFF. Required for MANUAL/MOTORIZED/AUTOMATIC.",GH_ParamAccess.item);
        p.AddTextParameter("Element Model","Model","SIMPLIFIED or DETAILED. DETAILED uses Table 8 multi-node properties supplied by an external M2-8/property owner.",GH_ParamAccess.item);
        p.AddBooleanParameter("Occupant Correction","Occupant","Apply Annex C Approach-1 correction where the reference scenario permits it.",GH_ParamAccess.item);
        p.AddIntegerParameter("Passive State Number","Passive #","Explicit normative/physical state used by the current passive strategy.",GH_ParamAccess.item);
        p.AddIntegerParameter("Passive State Extension","Passive Ext","State extension for passive strategy.",GH_ParamAccess.item);
        p.AddNumberParameter("TINT Fine→High","TINT 1","Operative-temperature threshold [°C], default 22.",GH_ParamAccess.item);
        p.AddNumberParameter("TINT High→Very High","TINT 2","Operative-temperature threshold [°C], default 24.",GH_ParamAccess.item);
        p[3].Optional=true;p[4].Optional=true;p[5].Optional=true;p[6].Optional=true;p[7].Optional=true;p[8].Optional=true;p[9].Optional=true;
    }
    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document,this,0,"Control Type",new[]{new EawValueListItemSpec("Automatic","\"AUTOMATIC\"",true),new EawValueListItemSpec("Manual","\"MANUAL\"",false),new EawValueListItemSpec("Motorized","\"MOTORIZED\"",false),new EawValueListItemSpec("Passive","\"PASSIVE\"",false),new EawValueListItemSpec("Integrated (unsupported)","\"INTEGRATED\"",false)});
        EawCanvasControlFactory.ScheduleValueList(document,this,1,"Element Family",new[]{new EawValueListItemSpec("Roller / chromogenic","\"ROLLER_CHROMOGENIC\"",true),new EawValueListItemSpec("Venetian","\"VENETIAN\"",false)});
        EawCanvasControlFactory.ScheduleValueList(document,this,2,"Space Category",new[]{new EawValueListItemSpec("Residential","\"RESIDENTIAL\"",true),new EawValueListItemSpec("Office","\"OFFICE\"",false)});
        EawCanvasControlFactory.ScheduleValueList(document,this,4,"Element Model",new[]{new EawValueListItemSpec("Simplified","\"SIMPLIFIED\"",true),new EawValueListItemSpec("Detailed","\"DETAILED\"",false)});
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Adaptive Settings","Settings","Iso52016Part3AdaptiveControlSettings.",GH_ParamAccess.item);p.AddTextParameter("Report","Report","Configuration and fail-closed scope.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da)
    {
        var type=EawDataAccess.Text(da,0,"AUTOMATIC").ToUpperInvariant() switch{"PASSIVE"=>Iso52016Part3ControlType.Passive,"MANUAL"=>Iso52016Part3ControlType.Manual,"MOTORIZED"=>Iso52016Part3ControlType.Motorized,"AUTOMATIC"=>Iso52016Part3ControlType.Automatic,"INTEGRATED"=>Iso52016Part3ControlType.Integrated,var x=>throw new ArgumentOutOfRangeException("Control Type",x,null)};
        var family=EawDataAccess.Text(da,1,"ROLLER_CHROMOGENIC").ToUpperInvariant() switch{"ROLLER_CHROMOGENIC"=>"external_or_integrated_roller_or_chromogenic","VENETIAN"=>"external_or_integrated_venetian",var x=>throw new ArgumentOutOfRangeException("Element Family",x,null)};
        var space=EawDataAccess.Text(da,2,"RESIDENTIAL").ToUpperInvariant() switch{"RESIDENTIAL"=>"residential","OFFICE"=>"office",var x=>throw new ArgumentOutOfRangeException("Space Category",x,null)};
        var model=EawDataAccess.Text(da,4,"SIMPLIFIED").ToUpperInvariant() switch{"SIMPLIFIED"=>Iso52016Part3AdaptiveElementModel.Simplified,"DETAILED"=>Iso52016Part3AdaptiveElementModel.Detailed,var x=>throw new ArgumentOutOfRangeException("Element Model",x,null)};
        var scenario=EawDataAccess.Text(da,3,string.Empty);if(string.IsNullOrWhiteSpace(scenario))scenario=null;
        var settings=new Iso52016Part3AdaptiveControlSettings(type,family,space,scenario,model,EawDataAccess.Boolean(da,5,true),EawDataAccess.Integer(da,6,1),EawDataAccess.Integer(da,7,1),EawDataAccess.Number(da,8,22),EawDataAccess.Number(da,9,24));settings.Validate();
        da.SetData(0,settings);da.SetData(1,$"ISO 52016-3 {type}; family={family}; space={space}; scenario={scenario??"n/a"}; model={model}. CNTRL_INTEGR has no ISO reference algorithm; detailed multi-node uses externally supplied Table 8 properties and Clause 6.5.2 convergence.");
    }
}
