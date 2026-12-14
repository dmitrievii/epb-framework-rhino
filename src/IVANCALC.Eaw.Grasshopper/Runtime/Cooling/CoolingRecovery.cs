namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Signed sensible exchange from the accepted cooling distribution receipt.
/// No extra purchased energy. Pipe ambient uses previous accepted zone air.
/// Current delivered cooling duty is iterated before commitment.</summary>
public static class CoolingRecovery
{
    public sealed record Receipt(string ZoneId,double AmbientCelsius,double TotalKwh,double ConvectiveKwh,double RadiantKwh)
    {public double? MatrixAppliedKwh {get;init;}}
    public static Receipt FromAccepted(HydronicCooling.Declaration p,HydronicCooling.Accepted h)
    {
        var zone=p.RecoveryZoneId??throw new InvalidOperationException("HF1C missing recovery zone");
        var a=h.Distribution?.AmbientHeat;
        if(a is not null&&(a.Count!=3||a.Any(x=>x.ZoneId!=zone||!double.IsFinite(x.SignedKwh)||!double.IsFinite(x.ConvectiveFraction)||x.ConvectiveFraction<0||x.ConvectiveFraction>1)))
            throw new InvalidOperationException("REF15B4-HF1C-HOLD: invalid signed ambient ownership");
        var q=a?.Sum(x=>x.SignedKwh)??0;var conv=a?.Sum(x=>x.SignedKwh*x.ConvectiveFraction)??0;var rad=a?.Sum(x=>x.SignedKwh*(1-x.ConvectiveFraction))??0;
        if(!double.IsFinite(q)||!double.IsFinite(h.RoomCelsius)||Math.Abs(q-conv-rad)>1e-8)throw new InvalidOperationException("HF1C ambient heat balance");
        return new(zone,h.RoomCelsius,q,conv,rad);
    }
}
