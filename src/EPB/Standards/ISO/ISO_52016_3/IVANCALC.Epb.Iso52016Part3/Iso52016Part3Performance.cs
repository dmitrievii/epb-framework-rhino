namespace IVANCALC.Epb.Iso52016Part3;

public sealed record Iso52016Part3EnergyImpact(
    double HeatingAbsoluteKilowattHoursPerSquareMetreYear,double HeatingRelativePercent,
    double CoolingAbsoluteKilowattHoursPerSquareMetreYear,double CoolingRelativePercent,
    double HeatingCoolingAbsoluteKilowattHoursPerSquareMetreYear,double HeatingCoolingRelativePercent);
public sealed record Iso52016Part3ComfortImpact(double LowTemperatureAbsoluteKelvinHours,double LowTemperatureRelativePercent,double HighTemperatureAbsoluteKelvinHours,double HighTemperatureRelativePercent);
public sealed record Iso52016Part3WeightedProperties(double MeanThermalTransmittanceWattsPerSquareMetreKelvin,double MeanSolarTransmittance,double MeanDaylightTransmittance);
public sealed record Iso52016Part3PerformanceCharacteristics(Iso52016Part3EnergyImpact Energy,Iso52016Part3ComfortImpact Comfort,Iso52016Part3WeightedProperties WeightedProperties,string ApplicabilityNote);

/// <summary>Native ISO 52016-3 Clause 6.10 post-processing. The returned indicators describe one building/climate/use/control combination and are not product information.</summary>
public static class Iso52016Part3Performance
{
    public static Iso52016Part3PerformanceCharacteristics Calculate(
        double usefulFloorAreaSquareMetres,
        double adaptiveHeatingKWh,double adaptiveCoolingKWh,double referenceHeatingKWh,double referenceCoolingKWh,
        IReadOnlyList<double> adaptiveOperativeTemperatureCelsius,IReadOnlyList<double> referenceOperativeTemperatureCelsius,IReadOnlyList<bool> occupied,IReadOnlyList<double> durationHours,
        IReadOnlyList<double> uValues,IReadOnlyList<double> indoorMinusOutdoorTemperatureKelvin,
        IReadOnlyList<double> gValues,IReadOnlyList<double> incidentSolarIrradianceWattsPerSquareMetre,
        IReadOnlyList<double> tauVValues,IReadOnlyList<double> incidentExternalIlluminanceLux)
    {
        Positive(usefulFloorAreaSquareMetres,nameof(usefulFloorAreaSquareMetres)); NonNeg(adaptiveHeatingKWh,nameof(adaptiveHeatingKWh));NonNeg(adaptiveCoolingKWh,nameof(adaptiveCoolingKWh));NonNeg(referenceHeatingKWh,nameof(referenceHeatingKWh));NonNeg(referenceCoolingKWh,nameof(referenceCoolingKWh));
        var dH=(adaptiveHeatingKWh-referenceHeatingKWh)/usefulFloorAreaSquareMetres;var dC=(adaptiveCoolingKWh-referenceCoolingKWh)/usefulFloorAreaSquareMetres;var dHC=((adaptiveHeatingKWh+adaptiveCoolingKWh)-(referenceHeatingKWh+referenceCoolingKWh))/usefulFloorAreaSquareMetres;
        var energy=new Iso52016Part3EnergyImpact(dH,Relative(adaptiveHeatingKWh,referenceHeatingKWh),dC,Relative(adaptiveCoolingKWh,referenceCoolingKWh),dHC,Relative(adaptiveHeatingKWh+adaptiveCoolingKWh,referenceHeatingKWh+referenceCoolingKWh));
        Same(adaptiveOperativeTemperatureCelsius.Count,referenceOperativeTemperatureCelsius.Count,occupied.Count,durationHours.Count);var al=0d;var rl=0d;var ah=0d;var rh=0d;
        for(var i=0;i<occupied.Count;i++){if(!double.IsFinite(durationHours[i])||durationHours[i]<0)throw new ArgumentOutOfRangeException(nameof(durationHours));if(!occupied[i])continue;al+=Math.Max(0,20-adaptiveOperativeTemperatureCelsius[i])*durationHours[i];rl+=Math.Max(0,20-referenceOperativeTemperatureCelsius[i])*durationHours[i];ah+=Math.Max(0,adaptiveOperativeTemperatureCelsius[i]-25)*durationHours[i];rh+=Math.Max(0,referenceOperativeTemperatureCelsius[i]-25)*durationHours[i];}
        var comfort=new Iso52016Part3ComfortImpact(al-rl,Relative(al,rl),ah-rh,Relative(ah,rh));
        var props=new Iso52016Part3WeightedProperties(Weighted(uValues,indoorMinusOutdoorTemperatureKelvin,true),Weighted(gValues,incidentSolarIrradianceWattsPerSquareMetre,false),Weighted(tauVValues,incidentExternalIlluminanceLux,false));
        return new(energy,comfort,props,"ISO 52016-3 Clause 6.10: scenario/building/climate/use/control performance indicators; not product information.");
    }

    public static double Relative(double candidate,double reference)=>reference==0?(candidate==0?0:double.NaN):100*(candidate-reference)/reference;
    public static double Weighted(IReadOnlyList<double> values,IReadOnlyList<double> weights,bool absoluteWeights)
    {
        if(values.Count==0||values.Count!=weights.Count)throw new ArgumentException("Values and weights must have the same non-zero count.");double n=0,d=0;
        for(var i=0;i<values.Count;i++){if(!double.IsFinite(values[i])||!double.IsFinite(weights[i]))throw new ArgumentOutOfRangeException(nameof(values));var w=absoluteWeights?Math.Abs(weights[i]):weights[i];if(w<0)throw new ArgumentOutOfRangeException(nameof(weights));n+=values[i]*w;d+=w;}return d==0?double.NaN:n/d;
    }
    private static void Same(params int[] n){if(n.Distinct().Count()!=1)throw new ArgumentException("Hourly KPI vectors must have equal lengths.");}
    private static void Positive(double x,string n){if(!(x>0)||!double.IsFinite(x))throw new ArgumentOutOfRangeException(n);}
    private static void NonNeg(double x,string n){if(x<0||!double.IsFinite(x))throw new ArgumentOutOfRangeException(n);}
}
