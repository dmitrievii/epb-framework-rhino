using System.Numerics;
using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Epb.Iso13786;

public static class Iso13786Equations
{
    public static double AngularFrequency(double periodSeconds)
    {
        RequirePositive(periodSeconds, nameof(periodSeconds));
        return 2.0 * Math.PI / periodSeconds;
    }

    // Formula (1)
    public static double Eq1Temperature(double meanTemperature, double amplitudeKelvin, double angularFrequencyRadPerSecond, double phaseRad, double timeSeconds)
    {
        RequireNonNegative(amplitudeKelvin, nameof(amplitudeKelvin));
        RequireNonNegative(angularFrequencyRadPerSecond, nameof(angularFrequencyRadPerSecond));
        return meanTemperature + amplitudeKelvin * Math.Cos(angularFrequencyRadPerSecond * timeSeconds + phaseRad);
    }

    // Formula (2)
    public static double Eq2HeatFlow(double meanHeatFlowWatts, double amplitudeWatts, double angularFrequencyRadPerSecond, double phaseRad, double timeSeconds)
    {
        RequireNonNegative(amplitudeWatts, nameof(amplitudeWatts));
        RequireNonNegative(angularFrequencyRadPerSecond, nameof(angularFrequencyRadPerSecond));
        return meanHeatFlowWatts + amplitudeWatts * Math.Cos(angularFrequencyRadPerSecond * timeSeconds + phaseRad);
    }

    // Formula (3)
    public static Complex Eq3ComplexAmplitude(double amplitude, double phaseRad)
    {
        RequireNonNegative(amplitude, nameof(amplitude));
        return Complex.FromPolarCoordinates(amplitude, phaseRad);
    }

    // Formula (4)
    public static Complex Eq4PeriodicHeatFlow(Complex lMmWattsPerKelvin, Complex lMnWattsPerKelvin, Complex thetaM, Complex thetaN) =>
        lMmWattsPerKelvin * thetaM - lMnWattsPerKelvin * thetaN;

    // Formula (5)
    public static double Eq5HeatCapacity(Complex lMmWattsPerKelvin, Complex lMnWattsPerKelvin, double angularFrequencyRadPerSecond)
    {
        RequirePositive(angularFrequencyRadPerSecond, nameof(angularFrequencyRadPerSecond));
        return Complex.Abs(lMmWattsPerKelvin - lMnWattsPerKelvin) / angularFrequencyRadPerSecond;
    }

    // Formula (6)
    public static Complex Eq6ThermalAdmittance(Complex heatFluxAmplitudeWattsPerSquareMetre, Complex temperatureAmplitudeKelvin)
    {
        if (temperatureAmplitudeKelvin == Complex.Zero) throw new DivideByZeroException("Temperature amplitude must be non-zero.");
        return heatFluxAmplitudeWattsPerSquareMetre / temperatureAmplitudeKelvin;
    }

    // Formula (7)
    public static Complex Eq7PeriodicThermalTransmittance(Complex heatFluxAmplitudeWattsPerSquareMetre, Complex oppositeTemperatureAmplitudeKelvin)
    {
        if (oppositeTemperatureAmplitudeKelvin == Complex.Zero) throw new DivideByZeroException("Opposite-side temperature amplitude must be non-zero.");
        return -heatFluxAmplitudeWattsPerSquareMetre / oppositeTemperatureAmplitudeKelvin;
    }

    // Formula (8), admittance form.
    public static double Eq8ArealHeatCapacity(Complex yMm, Complex yMn, double angularFrequencyRadPerSecond)
    {
        RequirePositive(angularFrequencyRadPerSecond, nameof(angularFrequencyRadPerSecond));
        return Complex.Abs(yMm - yMn) / angularFrequencyRadPerSecond;
    }

    // Formula (8), C/A identity.
    public static double Eq8ArealHeatCapacity(double heatCapacityJoulesPerKelvin, double areaSquareMetres)
    {
        RequireNonNegative(heatCapacityJoulesPerKelvin, nameof(heatCapacityJoulesPerKelvin));
        RequirePositive(areaSquareMetres, nameof(areaSquareMetres));
        return heatCapacityJoulesPerKelvin / areaSquareMetres;
    }

    // Formula (9)
    public static double Eq9HeatCapacity(double areaSquareMetres, double arealHeatCapacityJoulesPerSquareMetreKelvin)
    {
        RequireNonNegative(areaSquareMetres, nameof(areaSquareMetres));
        RequireNonNegative(arealHeatCapacityJoulesPerSquareMetreKelvin, nameof(arealHeatCapacityJoulesPerSquareMetreKelvin));
        return areaSquareMetres * arealHeatCapacityJoulesPerSquareMetreKelvin;
    }

    // Formula (10)
    public static double Eq10DecrementFactor(Complex periodicThermalTransmittance, double steadyStateThermalTransmittance)
    {
        RequirePositive(steadyStateThermalTransmittance, nameof(steadyStateThermalTransmittance));
        var result = Complex.Abs(periodicThermalTransmittance) / steadyStateThermalTransmittance;
        if (result > 1.0 + 1e-10) throw new InvalidOperationException($"ISO 13786 decrement factor must not exceed 1; calculated {result:R}.");
        return result;
    }

    // Formula (11)
    public static double Eq11PeriodicPenetrationDepth(double periodSeconds, double conductivityWattsPerMetreKelvin, double densityKilogramsPerCubicMetre, double specificHeatJoulesPerKilogramKelvin)
    {
        RequirePositive(periodSeconds, nameof(periodSeconds));
        RequirePositive(conductivityWattsPerMetreKelvin, nameof(conductivityWattsPerMetreKelvin));
        RequirePositive(densityKilogramsPerCubicMetre, nameof(densityKilogramsPerCubicMetre));
        RequirePositive(specificHeatJoulesPerKilogramKelvin, nameof(specificHeatJoulesPerKilogramKelvin));
        return Math.Sqrt(conductivityWattsPerMetreKelvin * periodSeconds / (Math.PI * densityKilogramsPerCubicMetre * specificHeatJoulesPerKilogramKelvin));
    }

    // Formula (12)
    public static (Complex TemperatureSide2, Complex HeatFluxSide2) Eq12ApplyMatrix(EpbComplexMatrix2x2 z, Complex temperatureSide1, Complex heatFluxSide1) =>
        (z.Z11 * temperatureSide1 + z.Z12 * heatFluxSide1, z.Z21 * temperatureSide1 + z.Z22 * heatFluxSide1);

    // Formula (13)
    public static double Eq13ThicknessRatio(double thicknessMetres, double penetrationDepthMetres)
    {
        RequireNonNegative(thicknessMetres, nameof(thicknessMetres));
        RequirePositive(penetrationDepthMetres, nameof(penetrationDepthMetres));
        return thicknessMetres / penetrationDepthMetres;
    }

    // Formula (14)
    public static EpbComplexMatrix2x2 Eq14HomogeneousLayerMatrix(double thicknessMetres, double conductivityWattsPerMetreKelvin, double penetrationDepthMetres)
    {
        RequireNonNegative(thicknessMetres, nameof(thicknessMetres));
        RequirePositive(conductivityWattsPerMetreKelvin, nameof(conductivityWattsPerMetreKelvin));
        RequirePositive(penetrationDepthMetres, nameof(penetrationDepthMetres));
        var xi = Eq13ThicknessRatio(thicknessMetres, penetrationDepthMetres);
        var sh = Math.Sinh(xi); var ch = Math.Cosh(xi); var s = Math.Sin(xi); var c = Math.Cos(xi);
        var z11 = new Complex(ch * c, sh * s);
        var z12 = -(penetrationDepthMetres / (2.0 * conductivityWattsPerMetreKelvin)) *
                  new Complex(sh * c + ch * s, ch * s - sh * c);
        var z21 = -(conductivityWattsPerMetreKelvin / penetrationDepthMetres) *
                  new Complex(sh * c - ch * s, sh * c + ch * s);
        return new EpbComplexMatrix2x2(z11, z12, z21, z11);
    }

    // Formula (15)
    public static EpbComplexMatrix2x2 Eq15AirLayerMatrix(double airLayerResistanceSquareMetreKelvinPerWatt)
    {
        RequireNonNegative(airLayerResistanceSquareMetreKelvinPerWatt, nameof(airLayerResistanceSquareMetreKelvinPerWatt));
        return new EpbComplexMatrix2x2(Complex.One, -airLayerResistanceSquareMetreKelvinPerWatt, Complex.Zero, Complex.One);
    }

    // Formula (16): Z = ZN ... Z2 Z1, layer 1 is side 1 / innermost for envelope components.
    public static EpbComplexMatrix2x2 Eq16ComponentMatrix(IReadOnlyList<EpbComplexMatrix2x2> layerMatricesFromSide1)
    {
        ArgumentNullException.ThrowIfNull(layerMatricesFromSide1);
        var z = EpbComplexMatrix2x2.Identity;
        foreach (var layer in layerMatricesFromSide1) z = layer.Multiply(z);
        return z;
    }

    // Formula (17)
    public static EpbComplexMatrix2x2 Eq17EnvironmentMatrix(EpbComplexMatrix2x2 surfaceToSurface, double resistanceSide1, double resistanceSide2) =>
        Eq18SurfaceResistanceMatrix(resistanceSide2).Multiply(surfaceToSurface).Multiply(Eq18SurfaceResistanceMatrix(resistanceSide1));

    // Formula (18)
    public static EpbComplexMatrix2x2 Eq18SurfaceResistanceMatrix(double resistanceSquareMetreKelvinPerWatt)
    {
        RequireNonNegative(resistanceSquareMetreKelvinPerWatt, nameof(resistanceSquareMetreKelvinPerWatt));
        return new EpbComplexMatrix2x2(Complex.One, -resistanceSquareMetreKelvinPerWatt, Complex.Zero, Complex.One);
    }

    // Formula (19)
    public static (Complex Y11, Complex Y22) Eq19ThermalAdmittances(EpbComplexMatrix2x2 z)
    {
        RequireNonZero(z.Z12, "Z12");
        return (-z.Z11 / z.Z12, -z.Z22 / z.Z12);
    }

    // Formula (20)
    public static double Eq20AdmittanceTimeShift(Complex admittance, double periodSeconds)
    {
        RequirePositive(periodSeconds, nameof(periodSeconds));
        return periodSeconds * Argument0To2Pi(admittance) / (2.0 * Math.PI);
    }

    // Formula (21)
    public static Complex Eq21ModifiedInternalPartitionAdmittance(Complex yMm, Complex yMn) => yMm - yMn;

    // Formula (22)
    public static double Eq22ArealHeatCapacitySide1(EpbComplexMatrix2x2 z, double periodSeconds)
    {
        RequirePositive(periodSeconds, nameof(periodSeconds)); RequireNonZero(z.Z12, "Z12");
        return periodSeconds * Complex.Abs((z.Z11 - Complex.One) / z.Z12) / (2.0 * Math.PI);
    }

    // Formula (23)
    public static double Eq23ArealHeatCapacitySide2(EpbComplexMatrix2x2 z, double periodSeconds)
    {
        RequirePositive(periodSeconds, nameof(periodSeconds)); RequireNonZero(z.Z12, "Z12");
        return periodSeconds * Complex.Abs((z.Z22 - Complex.One) / z.Z12) / (2.0 * Math.PI);
    }

    // Formula (24)
    public static Complex Eq24PeriodicThermalTransmittance(EpbComplexMatrix2x2 z)
    {
        RequireNonZero(z.Z12, "Z12");
        return -Complex.One / z.Z12;
    }

    // Formula (25)
    public static double Eq25DecrementFactor(Complex y12, double u0WattsPerSquareMetreKelvin) => Eq10DecrementFactor(y12, u0WattsPerSquareMetreKelvin);

    // Formula (26), literal printed equation using arg(Z12), retained separately due SRC-001.
    public static double Eq26LiteralTimeShiftFromZ12(EpbComplexMatrix2x2 z, double periodSeconds)
    {
        RequirePositive(periodSeconds, nameof(periodSeconds)); RequireNonZero(z.Z12, "Z12");
        return periodSeconds * ArgumentMinus2PiTo0(z.Z12) / (2.0 * Math.PI);
    }

    /// <summary>Semantic time shift of Y12 used by ISO/TR 52019-2 Annex I; kept distinct from literal Formula (26).</summary>
    public static double PeriodicTransmittanceTimeShiftFromY12(Complex y12, double periodSeconds)
    {
        RequirePositive(periodSeconds, nameof(periodSeconds)); RequireNonZero(y12, "Y12");
        return periodSeconds * ArgumentMinus2PiTo0(y12) / (2.0 * Math.PI);
    }

    // Formula (C.1)
    public static double C1ThinLayerHeatCapacity(double thicknessMetres, double density, double specificHeat, double penetrationDepthMetres, bool nextLayerIsInsulating)
    {
        RequireNonNegative(thicknessMetres, nameof(thicknessMetres)); RequirePositive(density, nameof(density)); RequirePositive(specificHeat, nameof(specificHeat)); RequirePositive(penetrationDepthMetres, nameof(penetrationDepthMetres));
        if (!(thicknessMetres < 0.5 * penetrationDepthMetres)) throw new InvalidOperationException("Formula (C.1) requires d < δ/2.");
        if (!nextLayerIsInsulating) throw new InvalidOperationException("Formula (C.1) requires the next layer to be an insulating material.");
        return thicknessMetres * density * specificHeat;
    }

    // Formula (C.2)
    public static double C2SemiInfiniteHeatCapacity(double penetrationDepthMetres, double density, double specificHeat, double firstLayerThicknessMetres)
    {
        RequirePositive(penetrationDepthMetres, nameof(penetrationDepthMetres)); RequirePositive(density, nameof(density)); RequirePositive(specificHeat, nameof(specificHeat)); RequireNonNegative(firstLayerThicknessMetres, nameof(firstLayerThicknessMetres));
        if (!(firstLayerThicknessMetres > 2.0 * penetrationDepthMetres)) throw new InvalidOperationException("Formula (C.2) requires first-layer thickness > 2δ.");
        return penetrationDepthMetres * density * specificHeat / Math.Sqrt(2.0);
    }

    // Formula (C.3)
    public static double C3MaximumEffectiveThickness(double periodSeconds, double conductivity, double density, double specificHeat)
    {
        RequirePositive(periodSeconds, nameof(periodSeconds)); RequirePositive(conductivity, nameof(conductivity)); RequirePositive(density, nameof(density)); RequirePositive(specificHeat, nameof(specificHeat));
        return Math.Sqrt(conductivity * periodSeconds / (2.0 * Math.PI * density * specificHeat));
    }

    // Formula (C.4)
    public static double C4EffectiveThicknessHeatCapacity(IEnumerable<(double ThicknessMetres, double Density, double SpecificHeat)> effectiveLayerParts)
    {
        ArgumentNullException.ThrowIfNull(effectiveLayerParts);
        double sum = 0;
        foreach (var x in effectiveLayerParts) { RequireNonNegative(x.ThicknessMetres, nameof(effectiveLayerParts)); RequirePositive(x.Density, nameof(effectiveLayerParts)); RequirePositive(x.SpecificHeat, nameof(effectiveLayerParts)); sum += x.ThicknessMetres * x.Density * x.SpecificHeat; }
        return sum;
    }

    // Corrected Formula (C.5): omega squared.
    public static double C5EquivalentArealHeatCapacity(double arealHeatCapacity, double periodSeconds, double surfaceResistance, double additionalMasslessResistance = 0)
    {
        RequireNonNegative(arealHeatCapacity, nameof(arealHeatCapacity)); RequirePositive(periodSeconds, nameof(periodSeconds)); RequireNonNegative(surfaceResistance, nameof(surfaceResistance)); RequireNonNegative(additionalMasslessResistance, nameof(additionalMasslessResistance));
        var omega = AngularFrequency(periodSeconds); var r = surfaceResistance + additionalMasslessResistance;
        return arealHeatCapacity / Math.Sqrt(1.0 + omega * omega * arealHeatCapacity * arealHeatCapacity * r * r);
    }

    public static double Argument0To2Pi(Complex value)
    {
        var a = Math.Atan2(value.Imaginary, value.Real);
        if (a < 0) a += 2.0 * Math.PI;
        return a;
    }

    public static double ArgumentMinus2PiTo0(Complex value)
    {
        var a = Math.Atan2(value.Imaginary, value.Real);
        if (a > 0) a -= 2.0 * Math.PI;
        return a;
    }

    internal static void RequirePositive(double value, string name)
    {
        if (!(value > 0.0) || !double.IsFinite(value)) throw new ArgumentOutOfRangeException(name, value, "Value must be finite and > 0.");
    }
    internal static void RequireNonNegative(double value, string name)
    {
        if (value < 0.0 || !double.IsFinite(value)) throw new ArgumentOutOfRangeException(name, value, "Value must be finite and >= 0.");
    }
    internal static void RequireNonZero(Complex value, string name)
    {
        if (!double.IsFinite(value.Real) || !double.IsFinite(value.Imaginary) || value == Complex.Zero) throw new ArgumentException($"{name} must be finite and non-zero.", name);
    }
}
