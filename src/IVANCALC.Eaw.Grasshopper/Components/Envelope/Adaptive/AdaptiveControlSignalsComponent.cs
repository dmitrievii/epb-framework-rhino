using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Iso52016Part3;

namespace IVANCALC.Eaw.Grasshopper.Components;

public sealed class AdaptiveControlSignalsComponent:GH_Component
{
    public AdaptiveControlSignalsComponent():base("Adaptive Signals — Validation","Adaptive Signals","Materializes external ISO 52016-3 DAY/HC/RAD/OCC/GLARE/DAYL control signals from incident-plane solar, occupancy and completed previous-24h history. TINT and HFLOW remain same-hour solver-coupled.","EAW",UiNormalization.AdaptivePanel){}
    public override Guid ComponentGuid=>new("A7200002-9E4C-4B7F-9C49-720000000002");public override GH_Exposure Exposure => GH_Exposure.hidden; // Validation-only adaptive signal injection; keep class and GUID for legacy files.
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddNumberParameter("Incident Plane Irradiance","I sol","Hourly irradiance incident on the adaptive element [W/m²], from ISO 52010/surface owner. Do not supply GHI unless the adaptive element is actually horizontal.",GH_ParamAccess.list);
        p.AddNumberParameter("Solar Height","Solar h","Optional hourly solar-height angles [deg]. If omitted, DAY is derived from incident irradiance.",GH_ParamAccess.list);p[1].Optional=true;
        p.AddNumberParameter("Occupancy Factor","Occupancy","Hourly non-negative occupancy diversity factor. >0 maps to OCC-AW and 0 to UNOCC unless an explicit mode override is supplied.",GH_ParamAccess.list);
        p.AddTextParameter("Occupancy Mode Override","OCC mode","Optional hourly OCC-AW / OCC-SLP / UNOCC. Sleep is never inferred from a diversity factor.",GH_ParamAccess.list);p[3].Optional=true;
        p.AddTextParameter("HC Method","HC Method","AM1 or AM2.",GH_ParamAccess.item);
        p.AddNumberParameter("Previous 24h Heating Need","QH-24","Completed previous-24h heating need [kWh], one per hour/context.",GH_ParamAccess.list);
        p.AddNumberParameter("Previous 24h Cooling Need","QC-24","Completed previous-24h cooling need [kWh], one per hour/context.",GH_ParamAccess.list);
        p.AddNumberParameter("Previous 24h Mean Operative T","Top-24","Completed previous-24h mean operative temperature [°C].",GH_ParamAccess.list);
        p.AddNumberParameter("Previous 24h Mean Outdoor T","Tout-24","Completed previous-24h mean outdoor temperature [°C].",GH_ParamAccess.list);
        p.AddNumberParameter("Internal Desk Illuminance","E desk","Optional calculated internal desk illuminance [lx]. If omitted DAYL is LX rather than invented.",GH_ParamAccess.list);p[9].Optional=true;
    }
    public override void AddedToDocument(GH_Document document){base.AddedToDocument(document);EawCanvasControlFactory.ScheduleValueList(document,this,4,"HC Method",new[]{new EawValueListItemSpec("AM1 · 24 h needs + operative T","\"AM1\"",true),new EawValueListItemSpec("AM2 · 24 h outdoor T","\"AM2\"",false)});}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Control Signals","Signals","Typed Iso52016Part3HourlyControlSignal rows for Adaptive Envelope Auto Control.",GH_ParamAccess.list);p.AddTextParameter("DAY","DAY","Materialized DAY modes.",GH_ParamAccess.list);p.AddTextParameter("HC","HC","Materialized HC modes.",GH_ParamAccess.list);p.AddTextParameter("OCC","OCC","Materialized occupancy modes.",GH_ParamAccess.list);p.AddTextParameter("Report","Report","Signal materialization summary.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da)
    {
        var irr=EawDataAccess.NumberList(da,0);if(irr.Count==0)throw new ArgumentException("Incident Plane Irradiance is required.");var n=irr.Count;var sh=EawDataAccess.NumberList(da,1);var occ=EawDataAccess.NumberList(da,2);Req(n,occ.Count,"Occupancy Factor");var occMode=Strings(da,3);if(occMode.Count!=0)Req(n,occMode.Count,"Occupancy Mode Override");var qh=EawDataAccess.NumberList(da,5);var qc=EawDataAccess.NumberList(da,6);var top=EawDataAccess.NumberList(da,7);var tout=EawDataAccess.NumberList(da,8);Req(n,qh.Count,"Previous 24h Heating Need");Req(n,qc.Count,"Previous 24h Cooling Need");Req(n,top.Count,"Previous 24h Mean Operative T");Req(n,tout.Count,"Previous 24h Mean Outdoor T");var desk=EawDataAccess.NumberList(da,9);if(desk.Count!=0)Req(n,desk.Count,"Internal Desk Illuminance");if(sh.Count!=0)Req(n,sh.Count,"Solar Height");var method=EawDataAccess.Text(da,4,"AM1").ToUpperInvariant() switch{"AM1"=>Iso52016Part3HcAutomaticMethod.PreviousCompleted24hNeedsAndOperativeTemperatureAM1,"AM2"=>Iso52016Part3HcAutomaticMethod.PreviousCompleted24hOutdoorTemperatureAM2,var x=>throw new ArgumentOutOfRangeException("HC Method",x,null)};
        var rows=Enumerable.Range(0,n).Select(i=>new Iso52016Part3AutomaticControlSeriesRow(sh.Count==0?null:sh[i],irr[i],occ[i],new(qh[i],qc[i],top[i],tout[i]),occMode.Count==0?null:occMode[i],desk.Count==0?null:desk[i])).ToArray();var sig=Iso52016Part3AutomaticControlSignalSeriesMaterializer.Materialize(rows,method);
        da.SetDataList(0,sig);da.SetDataList(1,sig.Select(x=>x.DayMode));da.SetDataList(2,sig.Select(x=>x.HcMode));da.SetDataList(3,sig.Select(x=>x.OccupancyMode));da.SetData(4,$"ISO 52016-3 automatic external control signals: {n} hour(s); HC={method}; incident-plane solar preserved; TINT/HFLOW remain Part1 same-hour coupled; DAYL={(desk.Count==0?"LX (no desk model supplied)":"AUTO from supplied desk illuminance")}.");
    }
    private static IReadOnlyList<string> Strings(IGH_DataAccess da,int i){var x=new List<string>();da.GetDataList(i,x);return x;}
    private static void Req(int n,int actual,string name){if(actual!=n)throw new ArgumentException($"{name} must contain {n} values; got {actual}.");}
}
