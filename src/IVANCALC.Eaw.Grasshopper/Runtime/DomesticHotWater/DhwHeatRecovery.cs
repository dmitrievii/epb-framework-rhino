namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>One explicitly located potable branch, loop and pump in one conditioned zone.
/// Causal ambient is the previous accepted zone air temperature, held for the hour.
/// All actual losses to that ambient become sensible gains, never a second purchase.
/// No claim of pipe wall dynamics, storage recovery or iterative ambient convergence.</summary>
public static class DhwHeatRecovery
{
    public sealed record Boundary(string ZoneId,double ConvectiveFraction);
    public sealed record Receipt(string ZoneId,double AmbientCelsius,double BranchKwh,double LoopKwh,double MotorKwh,double ConvectiveKwh,double RadiantKwh)
    {public double TotalKwh=>BranchKwh+LoopKwh+MotorKwh;}
    public static void Validate(Boundary b)
    {
        if(string.IsNullOrWhiteSpace(b.ZoneId)||!double.IsFinite(b.ConvectiveFraction)||b.ConvectiveFraction<0||b.ConvectiveFraction>1)
            throw DhwTankSource.Hold("invalid recoverable heat location/fraction");
    }
    public static Receipt FromAccepted(Boundary b,double ambient,DhwPotablePipe.Receipt pipe,DhwCirculation.Receipt? loop)
    {
        Validate(b);
        var total=pipe.PipeLossKwh+(loop?.LoopLossKwh??0)+(loop?.PumpAmbientKwh??0);
        if(!double.IsFinite(ambient)||!double.IsFinite(total)||total<0)throw DhwTankSource.Hold("invalid recoverable heat");
        return new(b.ZoneId,ambient,pipe.PipeLossKwh,loop?.LoopLossKwh??0,loop?.PumpAmbientKwh??0,total*b.ConvectiveFraction,total*(1-b.ConvectiveFraction));
    }
}
