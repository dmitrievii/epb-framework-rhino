namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Signed tank/zone transfer, never a second purchase. Ambient is previous
/// accepted zone air; tank discharge is iterated in the current hour.</summary>
public static class DhwStorageRecovery
{
    public sealed record Receipt(string ZoneId,double AmbientCelsius,double TotalKwh,double ConvectiveKwh,double RadiantKwh)
    {public double? MatrixAppliedKwh {get;init;}}
    public static Receipt FromAccepted(DhwHeatRecovery.Boundary boundary,double ambient,double exchange)
    {
        DhwHeatRecovery.Validate(boundary);
        if(!double.IsFinite(ambient)||!double.IsFinite(exchange))throw DhwTankSource.Hold("invalid signed storage heat exchange");
        return new(boundary.ZoneId,ambient,exchange,exchange*boundary.ConvectiveFraction,exchange*(1-boundary.ConvectiveFraction));
    }
}
