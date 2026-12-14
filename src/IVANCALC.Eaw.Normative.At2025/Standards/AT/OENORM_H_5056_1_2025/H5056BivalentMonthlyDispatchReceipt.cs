namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Non-posting validation-only trace of the exact climate bins and service conversion
/// consumed by the existing joint bivalent calculation. HGT in K*d, duration in h, heat/fuel in kWh.
/// The historical heating-day scaling and exact-class ownership remain source-open.</summary>
public sealed record H5056BivalentMonthlyDispatchReceipt(
    int Month, string BuildingClimateBasis, string FrequencyProfile, string FrequencyRegion,
    double BuildingMonthlyMeanCelsius, double FrequencyMonthlyMeanCelsius,
    double DailyAmplitudeKelvin, double MonthlyAmplitudeKelvin, bool MeanCenteredDiagnostic,
    double HeatingDays, double CalendarHours,
    IReadOnlyDictionary<int,double> HeatingDaysByClass, IReadOnlyDictionary<int,double> CalendarHoursByClass,
    double TotalDegreeDays, double HeatPumpDegreeDays, double BoilerDegreeDays, double ExactBivalenceDegreeDays,
    double RequiredHeatingKwh, double RequiredDhwKwh, double HeatPumpHeatingKwh, double BoilerHeatingKwh,
    double HeatPumpDhwKwh, double HeatPumpHeatingRuntimeHours, double HeatPumpDhwRuntimeHours,
    double HeatPumpHeatingElectricityKwh, double HeatPumpDhwElectricityKwh,
    double HeatPumpHeatingEnvironmentalKwh, double HeatPumpDhwEnvironmentalKwh,
    double LegacyBoilerHeatingFuelKwh, double LegacyBoilerDhwFuelKwh, bool StatutoryAdmission);
