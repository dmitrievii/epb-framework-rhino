namespace IVANCALC.Epb.Iso52016;

/// <summary>
/// Physical helper quantities for ISO 52016-1 Annex-D coupling. Air properties are the
/// Clause 6.3.6 / Table-20 values; no project-specific interzone airflow is invented here.
/// </summary>
public static class Iso52016AnnexD
{
    public const double SpecificHeatOfAirJoulesPerKilogramKelvin = 1006d;
    public const double AirDensityAtSeaLevelKilogramsPerCubicMetre = 1.204d;

    public static double AirDensityKilogramsPerCubicMetre(double altitudeMetres)
    {
        if (!double.IsFinite(altitudeMetres)) throw new ArgumentOutOfRangeException(nameof(altitudeMetres));
        var baseTerm = 1d - 0.00651d * altitudeMetres / 288d;
        if (!(baseTerm > 0d)) throw new ArgumentOutOfRangeException(nameof(altitudeMetres), altitudeMetres, "Altitude is outside the valid range of the ISO 52016 Table-20 density expression.");
        return AirDensityAtSeaLevelKilogramsPerCubicMetre * Math.Pow(baseTerm, 4.255d);
    }

    public static double VentilationHeatTransferCoefficientWattsPerKelvin(double volumeFlowCubicMetresPerSecond, double altitudeMetres)
    {
        if (volumeFlowCubicMetresPerSecond < 0d || !double.IsFinite(volumeFlowCubicMetresPerSecond))
            throw new ArgumentOutOfRangeException(nameof(volumeFlowCubicMetresPerSecond));
        return AirDensityKilogramsPerCubicMetre(altitudeMetres)
            * SpecificHeatOfAirJoulesPerKilogramKelvin
            * volumeFlowCubicMetresPerSecond;
    }

    public static double CubicMetresPerHourToCubicMetresPerSecond(double volumeFlowCubicMetresPerHour)
    {
        if (volumeFlowCubicMetresPerHour < 0d || !double.IsFinite(volumeFlowCubicMetresPerHour))
            throw new ArgumentOutOfRangeException(nameof(volumeFlowCubicMetresPerHour));
        return volumeFlowCubicMetresPerHour / 3600d;
    }
}
