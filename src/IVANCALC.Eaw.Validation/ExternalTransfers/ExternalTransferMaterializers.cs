using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Validation.ExternalTransfers;

/// <summary>Validation-only reconstruction of Q_TW,beh. This is not the production H 5056 module.</summary>
public static class H5056RecoverableDhwTransferMaterializer
{
    private static readonly int[] CalendarDays = {31,28,31,30,31,30,31,31,30,31,30,31};
    private static readonly int[] OfficeUsageDays = {23,20,23,22,23,22,23,23,22,23,22,23};
    public static MonthlyValues<EnergyKWh> Create(string family, double bgf)
    {
        var bf = 0.8 * bgf;
        var emission = 0.083 * bf; // H 5056-1 Table 4 + Table 5 (individual accounting => 0 W/m²)
        double branch, conditionedPipe, hoursPerUsageDay;
        IReadOnlyList<int> days;
        switch (family)
        {
            case "EFH":
                branch = 0.20 * bf * 2.42;
                conditionedPipe = (55.0 - 20.0) * (0.05 * bf * 0.45 * 1.13 + 0.05 * bf * 0.45 * 1.13);
                hoursPerUsageDay = 24.0; days = CalendarDays; break;
            case "MFH":
                branch = 0.20 * bf * 2.42; conditionedPipe = 0.0;
                hoursPerUsageDay = 24.0; days = CalendarDays; break;
            case "NWG":
                branch = 0.06 * bf * 2.42;
                conditionedPipe = (60.0 - 20.0) * (0.05 * bf * 0.24 * 1.35 + 0.05 * bf * 0.24 * 1.35);
                hoursPerUsageDay = 14.0; days = OfficeUsageDays; break;
            default: throw new ArgumentOutOfRangeException(nameof(family), family, "Unknown validation family.");
        }
        var equivalentPowerW = emission + branch + conditionedPipe;
        return new MonthlyValues<EnergyKWh>(days.Select(d => equivalentPowerW * d * hoursPerUsageDay / 1000.0));
    }
}

/// <summary>Validation-only H 5059 transfer reconstruction. Cooling-case lighting gains are transferred; B 8110 equation (64) applies 0.5 in heating.</summary>
public static class H5059LightingTransferMaterializer
{
    private static readonly int[] OfficeUsageDays = {23,20,23,22,23,22,23,23,22,23,22,23};
    public static double Variant2SpecificBelEb() =>
        0.85 * (380.0 / (90.0 * 0.60)) * 0.95 * (2250.0 * 0.67 + 250.0) / 1000.0 + 1.0 + 1.5;
    public static MonthlyValues<EnergyKWh> Create(int variant, double bgf)
    {
        var specific = variant switch { 1 => 25.76, 2 => Variant2SpecificBelEb(), _ => throw new ArgumentOutOfRangeException(nameof(variant)) };
        var annual = specific * bgf;
        var annualDays = OfficeUsageDays.Sum();
        return new MonthlyValues<EnergyKWh>(OfficeUsageDays.Select(d => annual * d / annualDays));
    }
}
