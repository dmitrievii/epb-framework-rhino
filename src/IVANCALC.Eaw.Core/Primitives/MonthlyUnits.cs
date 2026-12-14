namespace IVANCALC.Eaw.Core.Primitives;

/// <summary>Marker interface preventing accidental interchange of monthly quantities.</summary>
public interface IMonthlyUnit
{
    static abstract string Symbol { get; }
}

public readonly struct EnergyKWh : IMonthlyUnit { public static string Symbol => "kWh/M"; }
public readonly struct SpecificEnergyKWhPerSquareMetre : IMonthlyUnit { public static string Symbol => "kWh/(m2*M)"; }
public readonly struct TemperatureCelsius : IMonthlyUnit { public static string Symbol => "degC"; }
public readonly struct IrradiationKWhPerSquareMetre : IMonthlyUnit { public static string Symbol => "kWh/(m2*M)"; }
public readonly struct DurationHours : IMonthlyUnit { public static string Symbol => "h/M"; }
public readonly struct TimeConstantHours : IMonthlyUnit { public static string Symbol => "h"; }
public readonly struct DimensionlessFraction : IMonthlyUnit { public static string Symbol => "1"; }

public readonly struct TemperatureDifferenceKelvin : IMonthlyUnit { public static string Symbol => "K"; }
public readonly struct DaysPerMonth : IMonthlyUnit { public static string Symbol => "d/M"; }
public readonly struct AirChangeRatePerHour : IMonthlyUnit { public static string Symbol => "1/h"; }
public readonly struct ThermalConductanceWattsPerKelvin : IMonthlyUnit { public static string Symbol => "W/K"; }

/// <summary>Monthly vector marker for effective collector area in square metres.</summary>
public readonly struct AreaSquareMetres : IMonthlyUnit { public static string Symbol => "m2"; }
