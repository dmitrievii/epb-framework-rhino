using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Iso52016Part3;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>Advanced/validation authoring surface for ISO 52016-3 Table 34 AVF control with explicit hourly signals.</summary>
public sealed class ActivelyVentilatedFacadeControlComponent : GH_Component
{
    public ActivelyVentilatedFacadeControlComponent():base(
        "AVF Control — Validation","AVF Control",
        "Builds an ISO 52016-3 Table 34 AVF control plan. Every Table-34 rule requires an explicit candidate mode. DAY/HC/RAD are hourly control signals; NAT/HYB additionally require Table-17 wind/cloud inputs. OCC/GLARE/DAYL are not Table-34 selectors and are materialized to neutral valid values.",
        "EAW",UiNormalization.AdaptivePanel){}
    public override Guid ComponentGuid=>new("A719B7E3-9E4C-4B7F-9C49-719000000002");public override GH_Exposure Exposure => GH_Exposure.hidden; // Validation-only AVF control; production authoring uses Active Facade Control.

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("AVF States","States","List of Actively Ventilated Facade State bindings. Every mode selected by any Table-34 preference must exist for every referenced element.",GH_ParamAccess.list);
        p.AddTextParameter("DAY","DAY","Hourly DA/NI series.",GH_ParamAccess.list);p.AddTextParameter("HC","HC","Hourly HE/CO series for Table 34. AUTO is deliberately not accepted by the runtime without pre-materialization.",GH_ParamAccess.list);p.AddTextParameter("RAD","RAD","Hourly RL/RH series for Table 34. AUTO must be resolved upstream.",GH_ParamAccess.list);
        p.AddNumberParameter("Wind Velocity","v wind","Hourly Table-17 wind velocity [m/s], required for NAT/HYB.",GH_ParamAccess.list);p[4].Optional=true;p.AddNumberParameter("Wind Direction","dir wind","Hourly Table-17 wind direction [deg], required for NAT/HYB.",GH_ParamAccess.list);p[5].Optional=true;p.AddNumberParameter("Cloudiness","cloud","Hourly Table-17 cloudiness fraction 0..1, required for NAT/HYB.",GH_ParamAccess.list);p[6].Optional=true;
        p.AddTextParameter("DA HE RL","T34-1","Preference for T34-DA-HE-RL: AVF_IE or AVF_II.",GH_ParamAccess.item);p.AddTextParameter("DA HE RH","T34-2","Preference for T34-DA-HE-RH: AVF_EI or AVF_II.",GH_ParamAccess.item);p.AddTextParameter("DA CO RL HFLOUT","T34-3","Preference: AVF_EI or AVF_EE.",GH_ParamAccess.item);p.AddTextParameter("DA CO RL HFLIN","T34-4","Preference: AVF_IE or AVF_II.",GH_ParamAccess.item);p.AddTextParameter("DA CO RH","T34-5","Preference: AVF_IE or AVF_EE.",GH_ParamAccess.item);p.AddTextParameter("NI HE","T34-6","Preference: AVF_IE or AVF_II.",GH_ParamAccess.item);p.AddTextParameter("NI CO HFLOUT","T34-7","Preference: AVF_EI or AVF_EE.",GH_ParamAccess.item);p.AddTextParameter("NI CO HFLIN","T34-8","Preference: AVF_IE or AVF_II.",GH_ParamAccess.item);
        p.AddNumberParameter("Property Convergence Tolerance","Tol","Clause 6.5.2 property convergence tolerance; default 0.03 in the same unit.",GH_ParamAccess.item);p[15].Optional=true;p.AddIntegerParameter("Maximum Property Iterations","Max it","Maximum detailed property iterations; default 50.",GH_ParamAccess.item);p[16].Optional=true;
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("AVF Control","Control","Iso52016Part3AvfControlPlan for EPB Thermal Balance ISO52016+HOURLY.",GH_ParamAccess.item);p.AddTextParameter("Report","Report","Table-34 AVF control-plan summary.",GH_ParamAccess.item);}

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var raw=EawDataAccess.ObjectList(da,0).Select(Unwrap).Where(x=>x is not null).ToArray();if(raw.Length==0||raw.Any(x=>x is not Iso52016Part3AvfStateBinding))throw new ArgumentException("AVF States must contain only Actively Ventilated Facade State bindings.");var catalog=new Iso52016Part3AvfStateCatalog(raw.Cast<Iso52016Part3AvfStateBinding>());
        var day=Strings(da,1);var hc=Strings(da,2);var rad=Strings(da,3);var n=day.Count;if(n==0)throw new ArgumentException("Hourly DAY/HC/RAD series are required.");Req(n,hc.Count,"HC");Req(n,rad.Count,"RAD");
        var signals=Enumerable.Range(0,n).Select(i=>new Iso52016Part3HourlyControlSignal(day[i].Trim().ToUpperInvariant(),hc[i].Trim().ToUpperInvariant(),rad[i].Trim().ToUpperInvariant(),"OCC-AW","GN","LN")).ToArray();foreach(var s in signals)s.Validate();
        IReadOnlyList<Iso52016Part3Table17ClimateInput>? climate=null;if(catalog.Bindings.Any(x=>x.VentilationTypeIdentifier is "AVF_NAT" or "AVF_HYB")){var wind=EawDataAccess.NumberList(da,4);var dir=EawDataAccess.NumberList(da,5);var cloud=EawDataAccess.NumberList(da,6);Req(n,wind.Count,"Wind Velocity");Req(n,dir.Count,"Wind Direction");Req(n,cloud.Count,"Cloudiness");climate=Enumerable.Range(0,n).Select(i=>new Iso52016Part3Table17ClimateInput(wind[i],dir[i],cloud[i])).ToArray();foreach(var c in climate)c.Validate();}
        var ids=new[]{"T34-DA-HE-RL","T34-DA-HE-RH","T34-DA-CO-RL-HFLOUT","T34-DA-CO-RL-HFLIN","T34-DA-CO-RH","T34-NI-HE","T34-NI-CO-HFLOUT","T34-NI-CO-HFLIN"};var pref=new Dictionary<string,string>(StringComparer.Ordinal);for(var i=0;i<ids.Length;i++){var value=EawDataAccess.Text(da,7+i,string.Empty);if(string.IsNullOrWhiteSpace(value))throw new ArgumentException($"Explicit Table 34 preference {ids[i]} is required.");pref[ids[i]]=Iso52016Part3AvfControlPlan.CanonicalMode(value);}
        var plan=new Iso52016Part3AvfControlPlan(catalog,signals,pref,climate,EawDataAccess.Number(da,15,.03),EawDataAccess.Integer(da,16,50));
        // Full input-specific validation occurs in EPB Thermal Balance because this component intentionally does not own the Part1 model. Candidate validity can still be checked now.
        foreach(var rule in Iso52016Part3AdaptiveReferenceData.AvfRules){var mode=pref[rule.RuleId];if(!rule.CandidateAvfModes.Select(Iso52016Part3AvfControlPlan.CanonicalMode).Contains(mode,StringComparer.Ordinal))throw new InvalidOperationException($"Preferred mode {mode} is not a Table 34 candidate for {rule.RuleId}.");foreach(var id in catalog.ElementIds)_=catalog.Resolve(id,mode);}
        da.SetData(0,plan);da.SetData(1,$"ISO 52016-3 AVF Table-34 control: {n} hour(s), {catalog.ElementIds.Count} element(s), {catalog.Bindings.Count} physical binding(s), climate={(climate is null?"not required":"Table 17 supplied")}; tolerance={plan.PropertyConvergenceToleranceSameUnit:0.###}.");
    }

    private static IReadOnlyList<string> Strings(IGH_DataAccess da,int i){var x=new List<string>();da.GetDataList(i,x);return x;}private static void Req(int n,int actual,string name){if(actual!=n)throw new ArgumentException($"{name} must contain {n} hourly values; got {actual}.");}
    private static object? Unwrap(object? value){object? current=value;for(var i=0;i<5&&current is not null;i++){if(current is IGH_Goo goo){var next=goo.ScriptVariable();if(next is not null&&!ReferenceEquals(next,current)){current=next;continue;}}break;}return current;}
}
