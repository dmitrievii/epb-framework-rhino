namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>H5050-1:2025 §9.3, Eq.(138)/(139). The auxiliary input is the single
/// H5056-1 Eq.(257) receipt; useful solar yields are service-specific, not gross irradiance.
/// No allocation is inferred when positive auxiliary consumption has zero useful yield.</summary>
public static class H5050SolarAuxiliaryServiceAllocation
{
    public static (double HeatingKilowattHours, double DhwKilowattHours) Resolve(
        double solarAuxiliaryKilowattHours, double solarHeatingKilowattHours, double solarDhwKilowattHours)
    {
        if (!double.IsFinite(solarAuxiliaryKilowattHours) || solarAuxiliaryKilowattHours < 0 ||
            !double.IsFinite(solarHeatingKilowattHours) || solarHeatingKilowattHours < 0 ||
            !double.IsFinite(solarDhwKilowattHours) || solarDhwKilowattHours < 0)
            throw new InvalidOperationException("B12H: non-finite or negative solar allocation input");
        var totalYield = solarHeatingKilowattHours + solarDhwKilowattHours;
        if (!double.IsFinite(totalYield)) throw new InvalidOperationException("B12H: non-finite solar yield sum");
        if (solarAuxiliaryKilowattHours == 0) return (0,0);
        if (totalYield <= 0) throw new InvalidOperationException("B12H: Eq138/139 undefined for positive auxiliary with zero useful solar yield");
        var dhw = solarAuxiliaryKilowattHours * (solarDhwKilowattHours / totalYield);
        return (solarAuxiliaryKilowattHours-dhw, dhw);
    }
}
