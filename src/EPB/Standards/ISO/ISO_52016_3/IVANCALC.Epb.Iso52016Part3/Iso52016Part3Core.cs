using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Epb.Iso52016Part3;

public enum Iso52016Part3AdaptiveElementModel { Simplified, Detailed }
public enum Iso52016Part3ControlType { Passive, Manual, Motorized, Automatic, Integrated }
public enum Iso52016Part3AdaptiveElementType { DynamicSolarShading, ChromogenicGlazing, ActivelyVentilatedCavity }

public sealed record Iso52016Part3State(
    string StateId,
    double ThermalTransmittanceWattsPerSquareMetreKelvin,
    double TotalSolarEnergyTransmittance,
    double DaylightTransmittance,
    string ControlProvenance)
{
    public void Validate(){if(string.IsNullOrWhiteSpace(StateId))throw new ArgumentException("StateId required.");Pos(ThermalTransmittanceWattsPerSquareMetreKelvin);Frac(TotalSolarEnergyTransmittance);Frac(DaylightTransmittance);if(string.IsNullOrWhiteSpace(ControlProvenance))throw new ArgumentException("Control provenance required.");}
    private static void Pos(double x){if(!(x>0)||!double.IsFinite(x))throw new ArgumentOutOfRangeException(nameof(x));}
    private static void Frac(double x){if(x<0||x>1||!double.IsFinite(x))throw new ArgumentOutOfRangeException(nameof(x));}
}

public static class Iso52016Part3Equations
{
    /// <summary>Formula (1): linear environmental activation with directional hysteresis.</summary>
    public static double Formula1EnvironmentalProperty(double current,double previous,double xMin,double xMax,double yMin,double yMax,double hysteresisDifference=0,bool clamp=false)
    {
        if(!double.IsFinite(current)||!double.IsFinite(previous)||!double.IsFinite(xMin)||!double.IsFinite(xMax)||xMin==xMax)throw new ArgumentOutOfRangeException(nameof(current));
        if(hysteresisDifference<0||!double.IsFinite(hysteresisDifference))throw new ArgumentOutOfRangeException(nameof(hysteresisDifference));Frac(yMin);Frac(yMax);
        var signed=current>previous?hysteresisDifference/2:current<previous?-hysteresisDifference/2:0;
        var result=((current-xMin+signed)/(xMin-xMax))*(yMin-yMax)+yMin;
        return clamp?Math.Clamp(result,Math.Min(yMin,yMax),Math.Max(yMin,yMax)):result;
    }
    /// <summary>Formula (2): external illuminance from total irradiance.</summary>
    public static double Formula2ExternalIlluminance(double solarIrradianceWm2,double luminousEfficacyLmW=115){NonNeg(solarIrradianceWm2);Pos(luminousEfficacyLmW);return solarIrradianceWm2*luminousEfficacyLmW;}
    /// <summary>Formula (3), preserved as printed in ISO 52016-3.</summary>
    public static double Formula3DaylightGlareProbability(double externalIlluminanceLx){NonNeg(externalIlluminanceLx);return .25*6.22e-5*externalIlluminanceLx+.184;}
    /// <summary>Formula (4): simplified internal desk illuminance used for control-state selection.</summary>
    public static double Formula4InternalDeskIlluminance(double externalIlluminanceLx,double tauV,double heightAbove1m,double aDaylPerM,double bDaylLx)
    {NonNeg(externalIlluminanceLx);Frac(tauV);NonNeg(heightAbove1m);NonNeg(aDaylPerM);NonNeg(bDaylLx);return Math.Min(externalIlluminanceLx,aDaylPerM*tauV*heightAbove1m*externalIlluminanceLx+bDaylLx);}
    private static void Pos(double x){if(!(x>0)||!double.IsFinite(x))throw new ArgumentOutOfRangeException(nameof(x));}
    private static void NonNeg(double x){if(x<0||!double.IsFinite(x))throw new ArgumentOutOfRangeException(nameof(x));}
    private static void Frac(double x){if(x<0||x>1||!double.IsFinite(x))throw new ArgumentOutOfRangeException(nameof(x));}
}

/// <summary>Bridge from Part 3 controlled states to the existing ISO 52016-1 hourly transparent-element state seam.</summary>
public static class Iso52016Part3HourlyBridge
{
    public static IReadOnlyDictionary<string,IReadOnlyList<Iso52016HourlyTransparentState>> BuildTransparentStateSeries(
        IReadOnlyDictionary<string,IReadOnlyList<Iso52016Part3State>> statesByElement)
    {
        var result=new Dictionary<string,IReadOnlyList<Iso52016HourlyTransparentState>>(StringComparer.Ordinal);
        foreach(var (elementId,states) in statesByElement)
        {
            if(string.IsNullOrWhiteSpace(elementId)||states.Count==0)throw new ArgumentException("Part 3 state series requires an element id and at least one state.");
            var rows=new List<Iso52016HourlyTransparentState>(states.Count);
            foreach(var state in states){state.Validate();rows.Add(new(state.StateId,state.ThermalTransmittanceWattsPerSquareMetreKelvin,state.TotalSolarEnergyTransmittance,state.DaylightTransmittance,Iso52016Part3Standard.Source("6.5-6.9",note:state.ControlProvenance)));}
            result[elementId]=rows;
        }
        return result;
    }

    public static void RequireDetailedModelCouplingAvailable(Iso52016Part3AdaptiveElementModel model)
    {
        if(model is not (Iso52016Part3AdaptiveElementModel.Simplified or Iso52016Part3AdaptiveElementModel.Detailed))throw new ArgumentOutOfRangeException(nameof(model));
    }
}
