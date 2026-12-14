namespace IVANCALC.Epb.Iso14683;

public static class Iso14683Equations
{
    // Formula (1): transmission heat flow rate.
    public static double Eq1TransmissionHeatFlowWatts(double heatTransferCoefficientWattsPerKelvin, double internalTemperatureCelsius, double externalTemperatureCelsius)
        => heatTransferCoefficientWattsPerKelvin * (internalTemperatureCelsius - externalTemperatureCelsius);

    // Formula (2): total transmission heat-transfer coefficient.
    public static double Eq2TransmissionHeatTransferCoefficient(double direct, double ground, double unconditioned, double adjacent)
        => direct + ground + unconditioned + adjacent;

    // Formula (3): direct coefficient with plane, linear and point terms.
    public static double Eq3DirectHeatTransferCoefficient(
        IEnumerable<(double AreaSquareMetres, double UValueWattsPerSquareMetreKelvin)> planeElements,
        IEnumerable<(double LengthMetres, double PsiWattsPerMetreKelvin)> linearBridges,
        IEnumerable<double>? pointThermalTransmittancesWattsPerKelvin = null)
    {
        ArgumentNullException.ThrowIfNull(planeElements);
        ArgumentNullException.ThrowIfNull(linearBridges);
        double plane = planeElements.Sum(x => x.AreaSquareMetres * x.UValueWattsPerSquareMetreKelvin);
        double linear = linearBridges.Sum(x => x.LengthMetres * x.PsiWattsPerMetreKelvin);
        double point = pointThermalTransmittancesWattsPerKelvin?.Sum() ?? 0.0;
        return plane + linear + point;
    }
}
