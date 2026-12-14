using IVANCALC.Eaw.Core.TechnicalSystems;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>External once-through potable branch. Fixed on-flow, steady plug flow,
/// no inventory, circulation, standby or recovered heat. Shortage is represented by
/// an equivalent fraction of volume served at design outlet temperature.</summary>
public static class DhwPotablePipe
{
    public sealed record Boundary(double UaWPerK,double AmbientCelsius,double OnFlowLitresPerHour,double MaxInletCelsius);
    public sealed record Request(double DrawLitres,double OnHours,double InletCelsius,double TapNeedKwh,double PipeNeedKwh)
    {
        public double GeneratorNeedKwh=>TapNeedKwh+PipeNeedKwh;
    }
    public sealed record Receipt(Request Requested,double GeneratorDeliveredKwh,double ServedLitres,double TapDeliveredKwh,double PipeLossKwh);
    public static void Validate(Boundary b,double outlet)
    {
        if(!new[]{b.UaWPerK,b.AmbientCelsius,b.OnFlowLitresPerHour,b.MaxInletCelsius,outlet}.All(double.IsFinite)||b.UaWPerK<0||b.OnFlowLitresPerHour<=0||b.AmbientCelsius>=outlet||b.MaxInletCelsius<outlet)
            throw DhwTankSource.Hold("invalid external potable pipe boundary");
    }
    public static Request Plan(Boundary b,DhwTankSource.DirectDemand d,double litres,double hours)
    {
        var outlet=d.Demand.RequiredOutletCelsius;Validate(b,outlet);
        if(!double.IsFinite(litres)||litres<0||!double.IsFinite(hours)||hours<=0)throw DhwTankSource.Hold("invalid potable pipe interval");
        var on=litres/b.OnFlowLitresPerHour;
        if(on>hours+1e-10)throw DhwTankSource.Hold("potable draw exceeds authored pipe on-flow");
        if(litres==0)return new(0,0,outlet,0,0);
        var c=b.OnFlowLitresPerHour*d.DensityKgPerL*d.SpecificHeatKwhPerKgKelvin;
        var delta=outlet-b.AmbientCelsius;var exponent=b.UaWPerK/(1000*c);
        var inlet=b.AmbientCelsius+delta*Math.Exp(exponent);
        if(!double.IsFinite(inlet)||inlet>b.MaxInletCelsius+1e-9)throw DhwTankSource.Hold("potable pipe requires inlet temperature above declared limit");
        var logMean=exponent<1e-8?delta*(1+exponent/2):(inlet-outlet)/exponent;
        var loss=EffectiveEpbDistributionPumpEquations.PipeSegmentSignedEnergyKwh(b.UaWPerK,1,0,logMean,on);
        var need=d.NeedKwh(litres);
        if(!double.IsFinite(loss+need)||need<=0||loss<0)throw DhwTankSource.Hold("invalid potable pipe energy");
        return new(litres,on,inlet,need,loss);
    }
    public static Receipt Settle(Request r,double delivered)
    {
        if(!double.IsFinite(delivered)||delivered<0||delivered>r.GeneratorNeedKwh+1e-7*Math.Max(1,r.GeneratorNeedKwh))throw DhwTankSource.Hold("invalid potable pipe generator delivery");
        var f=r.GeneratorNeedKwh==0?0:Math.Min(1,delivered/r.GeneratorNeedKwh);
        return new(r,delivered,r.DrawLitres*f,r.TapNeedKwh*f,r.PipeNeedKwh*f);
    }
}
