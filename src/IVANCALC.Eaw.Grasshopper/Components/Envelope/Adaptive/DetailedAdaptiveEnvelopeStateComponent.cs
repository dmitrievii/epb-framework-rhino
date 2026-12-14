using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Iso52016Part3;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>Advanced fixed-property Table-8 binding. Variable ISO 15099/ISO 52022-3 property providers remain a programmatic/external-owner interface.</summary>
public sealed class DetailedAdaptiveEnvelopeStateComponent : GH_Component
{
    public DetailedAdaptiveEnvelopeStateComponent():base("Detailed State Override","Detailed State","Builds one executable ISO 52016-3 Table 8 detailed multi-node state binding from externally calculated properties. Node heat capacities are explicit exceptional component data; this component does not calculate ISO 15099/ISO 52022-3 properties.","EAW",UiNormalization.AdaptivePanel){}
    public override Guid ComponentGuid=>new("82D1737C-22B8-4D14-9A16-88D3F53AB971");public override GH_Exposure Exposure => GH_Exposure.secondary;
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddTextParameter("Element Id","Element","ISO 52016-1 transparent element id.",GH_ParamAccess.item);p.AddIntegerParameter("State Number","State #","Normative state number 1..23.",GH_ParamAccess.item);p.AddIntegerParameter("State Extension","Ext","State extension; default 1.",GH_ParamAccess.item);p[2].Optional=true;
        p.AddTextParameter("State Id","State Id","Physical detailed state identifier.",GH_ParamAccess.item);p.AddNumberParameter("Node Heat Capacities","K nodes","Externally supplied heat capacity of each node [J/(m²K)], one value per node.",GH_ParamAccess.list);
        p.AddIntegerParameter("Conductance From","From","One-based from-node for each conductance edge.",GH_ParamAccess.list);p.AddIntegerParameter("Conductance To","To","One-based to-node for each conductance edge.",GH_ParamAccess.list);p.AddNumberParameter("Node Conductance","H nodes","Conductance for each edge [W/(m²K)].",GH_ParamAccess.list);
        p.AddNumberParameter("hci","hci","Internal convective coefficient [W/(m²K)].",GH_ParamAccess.item);p.AddNumberParameter("hri","hri","Internal long-wave radiative coefficient [W/(m²K)].",GH_ParamAccess.item);p.AddNumberParameter("hce","hce","External convective coefficient for state [W/(m²K)].",GH_ParamAccess.item);p.AddNumberParameter("hre","hre","External long-wave radiative coefficient for state [W/(m²K)].",GH_ParamAccess.item);
        p.AddNumberParameter("Solar Absorptance by Node","a-sol","Effective solar absorptance, one value per node.",GH_ParamAccess.list);p.AddNumberParameter("Direct Solar Transmittance","tau-sol","Direct solar transmittance for state, 0..1.",GH_ParamAccess.item);p.AddNumberParameter("Daylight Transmittance","tau-v","Daylight transmittance for state, 0..1.",GH_ParamAccess.item);p.AddTextParameter("External Property Method","Method","Identifies the external M2-8/property owner, e.g. ISO 52022-3, ISO 15099 or a documented interface.",GH_ParamAccess.item);
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Detailed State Binding","Binding","Iso52016Part3DetailedAdaptiveStateBinding.",GH_ParamAccess.item);p.AddTextParameter("Report","Report","Table 8 fixed-property binding summary.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da)
    {
        var element=EawDataAccess.Text(da,0,string.Empty);var stateNo=EawDataAccess.Integer(da,1,1);var ext=EawDataAccess.Integer(da,2,1);var stateId=EawDataAccess.Text(da,3,string.Empty);var caps=EawDataAccess.NumberList(da,4);var from=Ints(da,5);var to=Ints(da,6);var h=EawDataAccess.NumberList(da,7);var abs=EawDataAccess.NumberList(da,12);
        if(caps.Count<2||caps.Count>10)throw new ArgumentException("Node Heat Capacities must define 2..10 nodes.");if(abs.Count!=caps.Count)throw new ArgumentException($"Solar Absorptance by Node must contain {caps.Count} values.");if(from.Count==0||from.Count!=to.Count||from.Count!=h.Count)throw new ArgumentException("Conductance From/To/H lists must have equal non-zero length.");
        var edges=Enumerable.Range(0,h.Count).Select(i=>new Iso52016Part3DetailedNodeConductance(from[i],to[i],h[i])).ToArray();var table8=new Iso52016Part3Table8DetailedStateInput(stateId,caps.Count,EawDataAccess.Number(da,8,2.5),EawDataAccess.Number(da,9,5.13),edges,EawDataAccess.Number(da,10,20),EawDataAccess.Number(da,11,4.14),abs,EawDataAccess.Number(da,13,0),EawDataAccess.Number(da,14,0));
        var snapshot=new Iso52016Part3DetailedPropertySnapshot(table8,caps,EawDataAccess.Text(da,15,string.Empty));var provider=new Iso52016Part3FixedDetailedPropertyProvider(snapshot);var binding=new Iso52016Part3DetailedAdaptiveStateBinding(element,stateNo,ext,provider);binding.Validate();da.SetData(0,binding);da.SetData(1,$"ISO 52016-3 Table 8 detailed fixed state: element={element}; state={stateNo}/{ext}; nodes={caps.Count}; edges={edges.Length}; external owner={provider.ProviderId}.");
    }
    private static IReadOnlyList<int> Ints(IGH_DataAccess da,int index){var x=new List<int>();da.GetDataList(index,x);return x;}
}
