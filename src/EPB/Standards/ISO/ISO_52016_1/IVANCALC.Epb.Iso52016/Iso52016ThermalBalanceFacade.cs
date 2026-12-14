using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Epb.Iso52016;

public static class Iso52016ThermalBalanceFacade
{
    public static EpbThermalBalanceResult CalculateMonthly(string zoneId, IReadOnlyList<Iso52016MonthlyPreprocessedMonth> months, string profileId = "ISO52016")
    {
        var calculated = Iso52016Monthly.CalculateFromPreprocessedTerms(months);
        var byMonth = months.ToDictionary(x => x.Month);
        var rows = calculated.Months.Select(x =>
        {
            var input = byMonth[x.Month];
            return new EpbThermalBalanceMonthResult(
                x.Month,
                x.HeatingNeedKilowattHours,
                x.CoolingNeedKilowattHours,
                input.TransmissionHeatTransferHeatingKilowattHours + input.VentilationHeatTransferHeatingKilowattHours,
                input.TransmissionHeatTransferCoolingKilowattHours + input.VentilationHeatTransferCoolingKilowattHours,
                input.InternalHeatGainsHeatingKilowattHours + input.SolarHeatGainsHeatingKilowattHours,
                input.InternalHeatGainsCoolingKilowattHours + input.SolarHeatGainsCoolingKilowattHours,
                x.HeatingGainUtilizationFactor,
                x.CoolingHeatTransferUtilizationFactor,
                x.HeatingTimeConstantHours,
                x.CoolingTimeConstantHours,
                input.IntermittentCoolingReductionFactor,
                null,
                "ISO52016-6.6-heating",
                "ISO52016-6.6-cooling");
        }).ToArray();
        var zone = new EpbThermalBalanceZoneResult(zoneId, rows, calculated.AnnualHeatingNeedKilowattHours, calculated.AnnualCoolingNeedKilowattHours);
        var result = new EpbThermalBalanceResult(
            profileId,
            EpbThermalBalanceMethod.Monthly,
            "Monthly",
            "EN ISO 52016-1:2017 Clause 6.6",
            new[] { zone },
            calculated.AnnualHeatingNeedKilowattHours,
            calculated.AnnualCoolingNeedKilowattHours,
            calculated.Diagnostics,
            new[] { Iso52016Standard.Source("6.6", note: "Generic monthly thermal-balance facade") });
        result.Validate();
        return result;
    }

    public static EpbThermalBalanceResult CalculateHourly(Iso52016HourlySolverInput input, string profileId = "ISO52016")
    {
        var calculated = Iso52016HourlySolver.Calculate(input);
        return ToThermalBalanceResult(input, calculated, profileId);
    }

    /// <summary>Transform an already calculated ISO 52016-1 hourly result into the common EPB result without executing the hourly solver a second time.</summary>
    public static EpbThermalBalanceResult ToThermalBalanceResult(Iso52016HourlySolverInput input,Iso52016HourlySolverResult calculated,string profileId="ISO52016")
    {
        if (input.Boundary.MonthIndexOneBased is null)
            throw new InvalidOperationException("The public hourly thermal-balance facade requires MonthIndexOneBased so exactly twelve monthly rows can be emitted.");
        if (calculated.Monthly is null) throw new InvalidOperationException("Hourly calculation did not produce monthly energy aggregation.");
        var rows = Enumerable.Range(1, 12).Select(m => new EpbThermalBalanceMonthResult(
            m,
            calculated.Monthly.HeatingKilowattHours[m - 1],
            calculated.Monthly.CoolingKilowattHours[m - 1],
            null, null, null, null, null, null, null, null, null, null,
            "ISO52016-hourly-aggregation", "ISO52016-hourly-aggregation")).ToArray();
        var hourly = new EpbThermalBalanceHourlyResult(
            calculated.SignedLoadWatts,
            calculated.OperativeTemperatureCelsius,
            calculated.AirTemperatureCelsius,
            calculated.MeanRadiantTemperatureCelsius,
            calculated.SolarGainWatts,
            input.InitializationHours,
            input.AnnualHours)
        {
            FreeFloatingOperativeTemperatureCelsius = calculated.FreeFloatingOperativeTemperatureCelsius,
            MonthIndexOneBased = input.Boundary.MonthIndexOneBased,
        };
        var zone = new EpbThermalBalanceZoneResult(
            input.Zone.ZoneId,
            rows,
            calculated.AnnualHeatingNeedKilowattHours,
            calculated.AnnualCoolingNeedKilowattHours,
            calculated.PeakHeatingLoadWatts,
            calculated.PeakCoolingLoadWatts,
            hourly);
        var result = new EpbThermalBalanceResult(
            profileId,
            EpbThermalBalanceMethod.Hourly,
            "Hourly",
            "EN ISO 52016-1:2017 Clause 6.5",
            new[] { zone },
            calculated.AnnualHeatingNeedKilowattHours,
            calculated.AnnualCoolingNeedKilowattHours,
            calculated.Diagnostics,
            new[] { calculated.Source });
        result.Validate();
        return result;
    }
}
