using IVANCALC.Eaw.Grasshopper.Runtime.Generation;
using System.ComponentModel;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Fixed on-flow independent AHU secondary circuit, external ambient only.
/// Reuses R7H6Distribution; no common-header mixing or zone heat recovery inferred.</summary>
public static class HydronicCoil
{
    public sealed record Declaration(PhysicalDistributionRuntime.Boundary Distribution,double WaterDensityKgM3,string HeaderEvidence);
    public sealed record Allocation(double TerminalKwh,PhysicalDistributionRuntime.Receipt? Distribution);
    static void Require(bool ok,string reason){if(!ok)throw new InvalidOperationException("HF2D-F-HF1-HOLD: "+reason);}
    public static void Validate(Declaration d,VentilationWaterSide.Parameters w,bool cooling)
    {
        Require(w is not null&&double.IsFinite(w.WaterMassFlowKgPerHour)&&w.WaterMassFlowKgPerHour>0&&double.IsFinite(w.WaterSpecificHeatKwhPerKgK)&&w.WaterSpecificHeatKwhPerKgK>0,"positive finite coil flow and water heat capacity required");
        PhysicalDistributionRuntime.Validate(d.Distribution);
        Require(double.IsFinite(d.WaterDensityKgM3)&&d.WaterDensityKgM3>0&&!string.IsNullOrWhiteSpace(d.HeaderEvidence),"explicit density and independent header evidence required");
        Require(new[]{d.Distribution.Supply.Location,d.Distribution.Return.Location,d.Distribution.Circulator.Location}.All(a=>a.ZoneId is null),"only external ambient supported");
        Require(w!.WaterMassFlowKgPerHour/d.WaterDensityKgM3<=d.Distribution.Circulator.DesignFlowM3h+1e-10,"coil flow exceeds pump design flow");
        Require(!cooling||d.Distribution.ColdPipesProtected,"cold pipes require explicit condensation protection");
    }
    public static IEnumerable<string> Ids(Declaration? d)=>d is null?Array.Empty<string>():new[]{d.Distribution.Supply.Id,d.Distribution.Return.Id,d.Distribution.Circulator.Id};
    public static double HeatingCoilInlet(Declaration d,VentilationWaterSide.Parameters w,double headerC)
    {
        Validate(d,w,false);var b=d.Distribution;var ambient=b.Supply.Location.ExternalCelsius!.Value;
        return ambient+(headerC-ambient)*Math.Exp(-b.Supply.UaWPerK/1000/(w.WaterMassFlowKgPerHour*w.WaterSpecificHeatKwhPerKgK));
    }
    public static Allocation Fit(string id,Declaration d,VentilationWaterSide.Parameters w,bool cooling,double inlet,double request,double budget,double hours)
    {
        Validate(d,w,cooling);Require(new[]{inlet,request,budget,hours}.All(double.IsFinite)&&request>=0&&budget>=0&&hours==1,"invalid whole-hour load boundary");
        if(request==0||budget==0)return new(0,null);
        var flow=w.WaterMassFlowKgPerHour/d.WaterDensityKgM3;var cv=w.WaterSpecificHeatKwhPerKgK*d.WaterDensityKgM3;
        var rate=flow*cv;var sign=cooling?-1d:1d;
        PhysicalDistributionRuntime.Receipt Eval(double q)=>PhysicalDistributionRuntime.Evaluate(id,d.Distribution,cooling,inlet,inlet-sign*q/(rate*hours),flow,cv,hours);
        var full=Eval(request);
        if(full.GeneratorKwh<=budget)return new(request,full);
        // Fixed flow: existing return-pipe exponential gives affine generator load.
        var slope=Math.Exp(-d.Distribution.Return.UaWPerK/1000/rate);
        Require(double.IsFinite(slope)&&slope>0,"invalid return pipe response");
        var cap=request-(full.GeneratorKwh-budget)/slope;
        if(cap<=1e-12)return new(0,null);
        var accepted=Eval(Math.BitDecrement(cap));
        Require(accepted.GeneratorKwh<=budget+1e-9&&Math.Abs(accepted.ResidualKwh(cooling))<1e-8,"generator reservation or distribution balance");
        return new(accepted.TerminalKwh,accepted);
    }
}

[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class AhuHydronicCoilDraft
{
    public bool Enabled {get;set;}
    public double? SupplyUaWPerK {get;set;}
    public double? ReturnUaWPerK {get;set;}
    public double? ExternalAmbientCelsius {get;set;}
    public double? WaterDensityKgM3 {get;set;}
    public double? DesignFlowM3h {get;set;}
    public double? DesignPressurePa {get;set;}
    public double? PumpEfficiency {get;set;}
    public double? MotorLossFractionToFluid {get;set;}
    public double? MinimumGeneratorCelsius {get;set;}
    public double? MaximumGeneratorCelsius {get;set;}
    public bool ColdPipesProtected {get;set;}
    public string? HeaderEvidence {get;set;}
    public override string ToString()=>Enabled?"Declared external secondary circuit":"Off";
    public HydronicCoil.Declaration? Build(string coilId,VentilationWaterSide.Parameters? water,bool cooling)
    {
        if(!Enabled)return null;
        double N(double? x,string label)=>x is double v&&double.IsFinite(v)?v:throw new InvalidOperationException("HF2D-F-HF1-HOLD: missing "+label);
        if(water is null)throw new InvalidOperationException("HF2D-F-HF1-HOLD: physical water-side coil required");
        var a=new PhysicalDistributionRuntime.Ambient(null,N(ExternalAmbientCelsius,"external ambient"));
        var boundary=new PhysicalDistributionRuntime.Boundary(new(coilId+":SupplyPipe",N(SupplyUaWPerK,"supply UA"),a),new(coilId+":ReturnPipe",N(ReturnUaWPerK,"return UA"),a),new(coilId+":Pump",N(DesignFlowM3h,"pump flow"),N(DesignPressurePa,"pump pressure"),N(PumpEfficiency,"pump efficiency"),N(MotorLossFractionToFluid,"motor heat partition"),a),N(MinimumGeneratorCelsius,"minimum generator temperature"),N(MaximumGeneratorCelsius,"maximum generator temperature"),ColdPipesProtected);
        var d=new HydronicCoil.Declaration(boundary,N(WaterDensityKgM3,"density"),HeaderEvidence??"");
        HydronicCoil.Validate(d,water,cooling);return d;
    }
}
