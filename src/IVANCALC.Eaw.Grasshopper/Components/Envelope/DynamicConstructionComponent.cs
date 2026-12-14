using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Iso13786;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>Country-neutral EN ISO 13786 M2-9 dynamic construction-property authoring.</summary>
public sealed class DynamicConstructionComponent : GH_Component
{
    public DynamicConstructionComponent() : base(
        "Dynamic Construction", "Dynamic Construction",
        "Calculates EN ISO 13786 M2-9 dynamic thermal characteristics from an Opaque Construction. The period describes sinusoidal property evaluation and is not the timestep of the AT2025 building solver.",
        "EAW", "03 Building Physics") { }

    public override Guid ComponentGuid => new("A3F9AB76-6AA5-46BC-BD87-32D0C1D0A9B5");
    public override GH_Exposure Exposure => GH_Exposure.primary;

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Construction", "C", "Opaque Construction with explicit λ, ρ and c for every material layer.", GH_ParamAccess.item);
        p.AddTextParameter("Period", "T", "ONE_HOUR, ONE_DAY, ONE_WEEK, ONE_YEAR or CUSTOM. This is the sinusoidal variation period, not a simulation timestep.", GH_ParamAccess.item);
        p.AddNumberParameter("Custom Period", "T h", "Custom period [h], required only for Period=CUSTOM.", GH_ParamAccess.item);
        p.AddTextParameter("Component Use", "Use", "ENVELOPE or INTERNAL_PARTITION.", GH_ParamAccess.item);
        p.AddTextParameter("Heat Flow", "Flow", "UPWARD, HORIZONTAL or DOWNWARD; controls ISO 6946 surface/air-layer resistance inputs.", GH_ParamAccess.item);
        p.AddNumberParameter("Area", "A", "Component area [m²] used to convert areal heat capacity κ to heat capacity C. Default 1 m² when unconnected.", GH_ParamAccess.item);
        p[2].Optional=true; p[5].Optional=true;
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document,this,1,"Period",new[]
        {
            new EawValueListItemSpec("1 day","\"ONE_DAY\"",true),
            new EawValueListItemSpec("1 hour","\"ONE_HOUR\"",false),
            new EawValueListItemSpec("1 week","\"ONE_WEEK\"",false),
            new EawValueListItemSpec("1 year","\"ONE_YEAR\"",false),
            new EawValueListItemSpec("Custom","\"CUSTOM\"",false),
        });
        EawCanvasControlFactory.ScheduleValueList(document,this,3,"Component Use",new[]
        {
            new EawValueListItemSpec("Envelope","\"ENVELOPE\"",true),
            new EawValueListItemSpec("Internal partition","\"INTERNAL_PARTITION\"",false),
        });
        EawCanvasControlFactory.ScheduleValueList(document,this,4,"Heat Flow",new[]
        {
            new EawValueListItemSpec("Horizontal","\"HORIZONTAL\"",true),
            new EawValueListItemSpec("Upward","\"UPWARD\"",false),
            new EawValueListItemSpec("Downward","\"DOWNWARD\"",false),
        });
        UiNormalization.ApplyDynamicPeriodVisibility(this,"ONE_DAY");
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Dynamic Performance", "Dynamic", "Full EN ISO 13786 transfer-matrix dynamic performance. Annex-C effective-thickness calculation remains available in the internal standard API/tests only.", GH_ParamAccess.item);
        p.AddNumberParameter("Kappa Inside", "κi", "Side-1/effective internal areal heat capacity [kJ/(m²·K)].", GH_ParamAccess.item);
        p.AddNumberParameter("Kappa Outside", "κe", "Side-2/effective external areal heat capacity [kJ/(m²·K)].", GH_ParamAccess.item);
        p.AddNumberParameter("Decrement Factor", "f", "Decrement factor. Available for FULL_MATRIX only.", GH_ParamAccess.item);
        p.AddNumberParameter("Time Shift", "Δt", "Periodic-transmittance semantic time shift [h] consistent with ISO/TR 52019-2 Annex I. Formula (26) literal Z12 value remains separately preserved in the typed result.", GH_ParamAccess.item);
        p.AddTextParameter("Report", "Report", "EN ISO 13786 calculation/provenance report.", GH_ParamAccess.item);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var construction=ResolveConstruction(EawDataAccess.Object(da,0));
        var periodToken=EawDataAccess.Text(da,1,"ONE_DAY");
        UiNormalization.ApplyDynamicPeriodVisibility(this,periodToken);
        var period=ResolvePeriod(periodToken,EawDataAccess.NullableNumber(da,2));
        var use=EawDataAccess.Text(da,3,"ENVELOPE").Trim().ToUpperInvariant() switch
        {
            "ENVELOPE"=>EpbDynamicComponentUse.Envelope,
            "INTERNAL_PARTITION"=>EpbDynamicComponentUse.InternalPartition,
            var x=>throw new ArgumentOutOfRangeException("Component Use",x,"Use ENVELOPE or INTERNAL_PARTITION.")
        };
        var flow=EawDataAccess.Text(da,4,"HORIZONTAL").Trim().ToUpperInvariant() switch
        {
            "UPWARD"=>EpbHeatFlowDirection.Upward,"HORIZONTAL"=>EpbHeatFlowDirection.Horizontal,"DOWNWARD"=>EpbHeatFlowDirection.Downward,
            var x=>throw new ArgumentOutOfRangeException("Heat Flow",x,"Use UPWARD, HORIZONTAL or DOWNWARD.")
        };
        var area=EawDataAccess.Number(da,5,1.0); if(!(area>0)||!double.IsFinite(area)) throw new ArgumentOutOfRangeException("Area");
        var result=Iso13786Calculator.CalculateDetailed(new EpbOpaqueConstruction(construction.Id+"-INTSIDE",construction.Name+" (interior side 1)",construction.Layers.Reverse().ToArray(),construction.Source){ScopeKind=construction.ScopeKind},period,area,use,flow,EpbDynamicApplicabilityState.PlaneOneDimensional);
        da.SetData(0,result); da.SetData(1,result.ArealHeatCapacitySide1JoulesPerSquareMetreKelvin/1000.0); da.SetData(2,result.ArealHeatCapacitySide2JoulesPerSquareMetreKelvin/1000.0);
        da.SetData(3,result.DecrementFactor); da.SetData(4,result.PeriodicTransmittanceSemanticTimeShiftSeconds/3600.0); da.SetData(5,Iso13786Reporting.Summary(result));
    }

    private static EpbOpaqueConstruction ResolveConstruction(object? raw)
    {
        raw=Unwrap(raw);
        var c=raw switch
        {
            EpbOpaqueConstruction direct=>direct,
            EawOpaqueConstruction value=>value.Data?.EpbConstruction,
            EawOpaqueConstructionGoo goo=>goo.Value.Data?.EpbConstruction,
            _=>null
        };
        return c ?? throw new ArgumentException("Construction must be an Opaque Construction retaining physical layers. Density and specific heat are required on every material layer for FULL_MATRIX.");
    }

    private static double ResolvePeriod(string raw,double? customHours)
    {
        var key=raw.Trim().ToUpperInvariant();
        if(Iso13786Tables.PracticalPeriodsSeconds.TryGetValue(key,out var seconds)) return seconds;
        if(key=="CUSTOM")
        {
            if(customHours is not { } h || !(h>0)||!double.IsFinite(h)) throw new ArgumentException("CUSTOM period requires Custom Period > 0 h.");
            return h*3600.0;
        }
        throw new ArgumentOutOfRangeException("Period",raw,"Use ONE_HOUR, ONE_DAY, ONE_WEEK, ONE_YEAR or CUSTOM.");
    }

    private static object? Unwrap(object? value)
    {
        object? current=value;
        for(int i=0;i<5&&current!=null;i++)
        {
            if(current is IGH_Goo goo){var next=goo.ScriptVariable();if(next!=null&&!ReferenceEquals(next,current)){current=next;continue;}}
            break;
        }
        return current;
    }
}
