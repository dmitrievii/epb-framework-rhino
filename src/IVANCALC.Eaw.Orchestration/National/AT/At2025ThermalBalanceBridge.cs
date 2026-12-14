using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Normalizes the already-calculated Austrian monthly demand result into the common EPB thermal-balance contract without recalculation.</summary>
public static class At2025ThermalBalanceBridge
{
    public const string ProfileId = "AT2025";

    public static EpbThermalBalanceResult FromMonthlyDemand(MonthlyDemandResult demand)
    {
        ArgumentNullException.ThrowIfNull(demand);
        var zones = demand.Zones.Select(z =>
        {
            var rows = Enumerable.Range(0, 12).Select(i => new EpbThermalBalanceMonthResult(
                i + 1,
                z.HeatingDemand[i],
                z.CoolingDemand[i],
                z.HeatTransferHeating[i],
                z.HeatTransferCooling[i],
                z.HeatGainsHeating[i],
                z.HeatGainsCooling[i],
                z.UtilizationFactorHeating[i],
                z.UtilizationFactorCooling[i],
                z.TimeConstantHeatingHours[i],
                z.TimeConstantCoolingHours[i],
                null,
                z.CoolingCorrectionFactor[i],
                z.HeatingBranchByMonth[i],
                z.CoolingBranchByMonth[i])
            {
                HeatingBalanceRatio = z.GainLossRatioHeating[i],
                CoolingBalanceRatio = z.GainLossRatioCooling[i],
                HeatingNumericalParameter = z.NumericalParameterHeating[i],
                CoolingNumericalParameter = z.NumericalParameterCooling[i],
            }).ToArray();
            return new EpbThermalBalanceZoneResult(
                z.ZoneId.Value,
                rows,
                z.AnnualHeatingDemandKilowattHours,
                z.AnnualCoolingDemandKilowattHours);
        }).ToArray();
        var result = new EpbThermalBalanceResult(
            ProfileId,
            EpbThermalBalanceMethod.Monthly,
            "Monthly",
            "EN ISO 52016-1 shared monthly balance + ÖNORM B 8110-6-1:2025 national application",
            zones,
            demand.AnnualHeatingDemandKilowattHours,
            demand.AnnualCoolingDemandKilowattHours,
            new[]
            {
                "AT2025 monthly result normalized without recalculation.",
                "Common utilization-factor and balance mathematics is owned by Iso52016MonthlyBalanceKernel; B 8110-6-1 national materialization/branches and f_corr remain national semantics.",
                "NationalCoolingCorrectionFactor is B 8110 f_corr; CoolingIntermittencyReductionFactor is intentionally null and must not be aliased to ISO a_C,red."
            },
            new[]
            {
                new EpbSourceReference("EN_ISO_52016_1", "2017", "6.6", EvidenceStatus: EpbSourceEvidenceStatus.Normative, Note: "Shared monthly utilization/balance parent method"),
                new EpbSourceReference("OENORM_B_8110_6_1", "2025-10-15", "10.2-10.5", EvidenceStatus: EpbSourceEvidenceStatus.NationallyDetermined, Note: "Austrian monthly application branches and cooling f_corr")
            });
        result.Validate();
        return result;
    }
}
