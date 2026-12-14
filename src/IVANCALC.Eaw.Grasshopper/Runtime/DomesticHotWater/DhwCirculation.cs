using IVANCALC.Eaw.Core.TechnicalSystems;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Steady independent external recirculation loop, separate from the draw branch.
/// Scheduled duty is a request; tap is prioritized and the loop runs for an equivalent
/// fraction of the requested time if generator energy is insufficient. No pipe inertia,
/// thermal mixing dynamics, pressure network or gains to conditioned zones.</summary>
public static class DhwCirculation
{
    public sealed record Boundary(string PumpId,double LoopUaWPerK,double AmbientCelsius,double FlowLitresPerHour,
        double PressurePa,double Efficiency,double MotorLossFractionToWater,IReadOnlyList<double> DutyHoursByClock);
    public sealed record Request(string PumpId,double RequestedHours,double SupplyCelsius,double ReturnCelsius,
        double LoopLossKwh,double PumpElectricKwh,double PumpToWaterKwh,double GeneratorNeedKwh);
    public sealed record Receipt(Request Requested,double GeneratorDeliveredKwh,double ActualHours,double LoopLossKwh,
        double PumpElectricKwh,double PumpToWaterKwh,double PumpAmbientKwh);
    public static void Validate(Boundary b)
    {
        if(string.IsNullOrWhiteSpace(b.PumpId)||!new[]{b.LoopUaWPerK,b.AmbientCelsius,b.FlowLitresPerHour,b.PressurePa,b.Efficiency,b.MotorLossFractionToWater}.All(double.IsFinite)||b.LoopUaWPerK<=0||b.FlowLitresPerHour<=0||b.PressurePa<=0||b.Efficiency<=0||b.Efficiency>1||b.MotorLossFractionToWater<0||b.MotorLossFractionToWater>1||b.DutyHoursByClock.Count!=24||b.DutyHoursByClock.Any(x=>!double.IsFinite(x)||x<0||x>1))
            throw DhwTankSource.Hold("invalid external circulation boundary");
    }
    public static Request Plan(Boundary b,DhwTankSource.DirectDemand d,double supply,int clock)
    {
        Validate(b);if(clock<1||clock>24||!double.IsFinite(supply)||supply<=b.AmbientCelsius)throw DhwTankSource.Hold("invalid external circulation temperature or clock");
        var hours=b.DutyHoursByClock[clock-1];var c=b.FlowLitresPerHour*d.DensityKgPerL*d.SpecificHeatKwhPerKgKelvin;
        var exponent=b.LoopUaWPerK/(1000*c);var ret=b.AmbientCelsius+(supply-b.AmbientCelsius)*Math.Exp(-exponent);
        var logMean=exponent<1e-8?(supply-b.AmbientCelsius)*(1-exponent/2):(supply-ret)/exponent;
        var lossRate=EffectiveEpbDistributionPumpEquations.PipeSegmentSignedEnergyKwh(b.LoopUaWPerK,1,0,logMean,1);
        var hydraulic=EffectiveEpbDistributionPumpEquations.HydraulicPowerKwFromPaM3s(b.PressurePa,b.FlowLitresPerHour/3_600_000d);
        var electric=EffectiveEpbDistributionPumpEquations.PumpElectricityKwh(hydraulic,1/b.Efficiency);
        var water=hydraulic+(electric-hydraulic)*b.MotorLossFractionToWater;
        if(!double.IsFinite(lossRate)||!double.IsFinite(electric)||!double.IsFinite(water)||lossRate<=water)
            throw DhwTankSource.Hold("external circulation requires positive net generator heat");
        return new(b.PumpId,hours,supply,ret,lossRate*hours,electric*hours,water*hours,(lossRate-water)*hours);
    }
    public static Receipt Settle(Request r,double delivered)
    {
        if(!double.IsFinite(delivered)||delivered<0||delivered>r.GeneratorNeedKwh+1e-7*Math.Max(1,r.GeneratorNeedKwh))throw DhwTankSource.Hold("invalid circulation generator delivery");
        var f=r.GeneratorNeedKwh==0?0:Math.Min(1,delivered/r.GeneratorNeedKwh);
        return new(r,delivered,r.RequestedHours*f,r.LoopLossKwh*f,r.PumpElectricKwh*f,r.PumpToWaterKwh*f,(r.PumpElectricKwh-r.PumpToWaterKwh)*f);
    }
}
