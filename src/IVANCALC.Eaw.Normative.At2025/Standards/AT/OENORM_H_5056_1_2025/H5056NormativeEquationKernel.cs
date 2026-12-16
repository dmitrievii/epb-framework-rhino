using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

public sealed record H5056CombinedGenerationLossAllocation(
    double TotalCombinedGenerationLossKilowattHours,
    double HeatingShare,
    double DhwShare,
    double HeatingAllocatedLossKilowattHours,
    double DhwAllocatedLossKilowattHours,
    double AllocationIdentityDeltaKilowattHours);

/// <summary>
/// UI-independent scalar/vector equation kernel for the principal H 5056-1:2025 monthly balance
/// relations. The methods intentionally contain no validation-case target values and perform no
/// normative rounding. Branch-specific default lookup is separated from the equations.
/// </summary>
public static class H5056NormativeEquationKernel
{
    /// <summary>Existing validated H5056 heating-only service boundary: the
    /// signed B8110 monthly quantity remains unchanged upstream. Only its
    /// heating-period contribution to Eq19/74 is nonnegative. This is a
    /// preparation convention shared by local and common physical networks,
    /// not an additional normative equation or heating-period override.</summary>
    public static double HeatingPeriodServiceContribution(double signedMonthlyEnergy,double heatingPeriodFraction)
    {
        RequireFinite(signedMonthlyEnergy,nameof(signedMonthlyEnergy));
        RequireFraction(heatingPeriodFraction,nameof(heatingPeriodFraction));
        return Math.Max(0.0,signedMonthlyEnergy*heatingPeriodFraction);
    }

    public static double Eq8MonthlyUsefulDhw(double dailyDhwWhPerSquareMetre, double grossFloorAreaSquareMetres, double usageDays)
    {
        RequireNonNegative(dailyDhwWhPerSquareMetre, nameof(dailyDhwWhPerSquareMetre));
        RequirePositive(grossFloorAreaSquareMetres, nameof(grossFloorAreaSquareMetres));
        RequireNonNegative(usageDays, nameof(usageDays));
        return dailyDhwWhPerSquareMetre * grossFloorAreaSquareMetres * usageDays / 1000.0;
    }

    public static (double HeatingShare, double DhwShare) Eq9To12DemandShares(double heatingRequired, double dhwRequired)
    {
        RequireNonNegative(heatingRequired, nameof(heatingRequired));
        RequireNonNegative(dhwRequired, nameof(dhwRequired));
        // Eq. (10) fixes r_h=1 when Q*_TW=0; Eq. (12) fixes r_tw=1 when Q*_H=0.
        // If both demands are exactly zero there is no energy to allocate; return a deterministic
        // neutral split (0,0) rather than manufacturing a fictitious unit share.
        if (heatingRequired == 0.0 && dhwRequired == 0.0) return (0.0, 0.0);
        if (dhwRequired == 0.0) return (1.0, 0.0);
        if (heatingRequired == 0.0) return (0.0, 1.0);
        var total = heatingRequired + dhwRequired;
        return (heatingRequired / total, dhwRequired / total);
    }

    /// <summary>
    /// H 5056-1 Eq. (9)-(12), inserted into Eq. (58) and Eq. (27): allocate one combined
    /// generation-loss quantity Qkom,WB to heating and DHW.  This is an accounting split only;
    /// it must not recalculate or duplicate the combined loss.
    /// </summary>
    public static H5056CombinedGenerationLossAllocation Eq27And58AllocateCombinedGenerationLoss(
        double totalCombinedGenerationLossKilowattHours,
        double heatingRequiredKilowattHours,
        double dhwRequiredKilowattHours)
    {
        RequireNonNegative(totalCombinedGenerationLossKilowattHours, nameof(totalCombinedGenerationLossKilowattHours));
        var shares = Eq9To12DemandShares(heatingRequiredKilowattHours, dhwRequiredKilowattHours);
        if (totalCombinedGenerationLossKilowattHours > 0.0 && shares.HeatingShare == 0.0 && shares.DhwShare == 0.0)
            throw new H5056UnallocatedCombinedGenerationLossException(totalCombinedGenerationLossKilowattHours, "A positive Qkom,WB cannot be allocated when QH*=QTW*=0.");
        var heating = totalCombinedGenerationLossKilowattHours * shares.HeatingShare;
        var dhw = totalCombinedGenerationLossKilowattHours * shares.DhwShare;
        return new(
            totalCombinedGenerationLossKilowattHours,
            shares.HeatingShare,
            shares.DhwShare,
            heating,
            dhw,
            totalCombinedGenerationLossKilowattHours - heating - dhw);
    }

    public static double Eq13AnnualHeatingEnergyDemand(IEnumerable<double> monthlyHeatingEnergyDemand) =>
        SumFinite(monthlyHeatingEnergyDemand, nameof(monthlyHeatingEnergyDemand));

    public static double Eq15MonthlyHeatingEnergyDemand(
        double heatTransferLosses,
        double heatingSystemLosses,
        double airHeatingDemand,
        double solarHeatingYield,
        double heatPumpEnvironmentalYieldHeating,
        double utilizationFactor,
        double internalAndSolarHeatGains,
        double recoverableHeatingLosses,
        double recoverableDhwLosses,
        double recoverableSolarLosses,
        double recoverableAirHeatingLosses,
        double heatingPeriodFraction = 1.0)
    {
        RequireFraction(utilizationFactor, nameof(utilizationFactor));
        RequireFraction(heatingPeriodFraction, nameof(heatingPeriodFraction));
        var value = heatTransferLosses * heatingPeriodFraction + heatingSystemLosses + airHeatingDemand
                    - solarHeatingYield - heatPumpEnvironmentalYieldHeating
                    - utilizationFactor * (internalAndSolarHeatGains * heatingPeriodFraction + recoverableHeatingLosses
                                           + recoverableDhwLosses + recoverableSolarLosses + recoverableAirHeatingLosses);
        return Math.Max(0.0, value);
    }

    public static double Eq16MonthlyDhwHeatingEnergyDemand(
        double usefulDhw,
        double dhwSystemLosses,
        double solarDhwYield,
        double heatPumpEnvironmentalYieldDhw,
        double dhwDistributionAuxiliary,
        double dhwHeatExchangerAuxiliary)
    {
        var value = usefulDhw + dhwSystemLosses - solarDhwYield - heatPumpEnvironmentalYieldDhw
                    - 0.5 * (dhwDistributionAuxiliary + dhwHeatExchangerAuxiliary);
        return Math.Max(0.0, value);
    }

    /// <summary>
    /// H 5056-1 equation (19): gain/loss ratio used by the heating-system utilization factor.
    /// The caller supplies Qg*fH as base building gains and the recoverable H 5056 losses separately.
    /// </summary>
    public static double Eq19HeatingGainLossRatio(
        double heatTransferLossesTimesHeatingPeriodFraction,
        double baseHeatGainsTimesHeatingPeriodFraction,
        double recoverableHeatingLosses,
        double recoverableDhwLosses,
        double recoverableSolarLosses,
        double recoverableAirHeatingLosses)
    {
        RequireNonNegative(heatTransferLossesTimesHeatingPeriodFraction, nameof(heatTransferLossesTimesHeatingPeriodFraction));
        RequireNonNegative(baseHeatGainsTimesHeatingPeriodFraction, nameof(baseHeatGainsTimesHeatingPeriodFraction));
        var gains = baseHeatGainsTimesHeatingPeriodFraction
                    + SumNonNegative(recoverableHeatingLosses, recoverableDhwLosses, recoverableSolarLosses, recoverableAirHeatingLosses);
        if (heatTransferLossesTimesHeatingPeriodFraction == 0.0)
            return gains == 0.0 ? 0.0 : double.PositiveInfinity;
        return gains / heatTransferLossesTimesHeatingPeriodFraction;
    }

    /// <summary>One utilization boundary for H5056 Eq. (17)-(19), shared by solar
    /// allocation and final service balance. Inputs Ql*fH and Qg*fH are distinct
    /// from unscaled recoverable equipment heat. No auxiliary heat enters Eq. (19).
    /// Existing zero-loss limiting behavior is preserved, not newly admitted.</summary>
    public static (double Gamma, double Eta) EvaluateSystemGainUtilization(
        double transferTimesFraction, double gainsTimesFraction, double recoverableHeating,
        double recoverableDhw, double recoverableSolar, double recoverableAir, double numericalParameter)
    {
        var gamma = Eq19HeatingGainLossRatio(transferTimesFraction, gainsTimesFraction,
            recoverableHeating, recoverableDhw, recoverableSolar, recoverableAir);
        var eta = double.IsPositiveInfinity(gamma) ? 0.0 : Eq17To18UtilizationFactor(gamma, numericalParameter);
        return (gamma, eta);
    }

    public static double Eq14MonthlyHeatingEnergyDemand(
        double heatingEnergyDemandHeating,
        double heatingEnergyDemandDhw,
        double auxiliaryEnergy)
    {
        RequireNonNegative(heatingEnergyDemandHeating, nameof(heatingEnergyDemandHeating));
        RequireNonNegative(heatingEnergyDemandDhw, nameof(heatingEnergyDemandDhw));
        RequireNonNegative(auxiliaryEnergy, nameof(auxiliaryEnergy));
        return heatingEnergyDemandHeating + heatingEnergyDemandDhw + auxiliaryEnergy;
    }

    public static double Eq17To18UtilizationFactor(double gamma, double a, double equalityTolerance = 1e-12)
    {
        RequirePositive(a, nameof(a));
        if (Math.Abs(gamma - 1.0) <= equalityTolerance)
            return a / (a + 1.0);
        var numerator = 1.0 - Math.Pow(gamma, a);
        var denominator = 1.0 - Math.Pow(gamma, a + 1.0);
        if (Math.Abs(denominator) <= equalityTolerance)
            throw new InvalidOperationException("H 5056-1 utilization-factor denominator is numerically zero.");
        return numerator / denominator;
    }

    /// <summary>H 5056-1:2025 Eq. (20), all terms in kWh/month. Only losses in heated
    /// rooms enter the recoverable storage and distribution terms; total storage loss remains a service loss.</summary>
    public static double Eq20RecoverableHeatingLosses(
        double heatingEmissionLoss, double conditionedDistributionLoss, double conditionedStorageLoss) =>
        SumNonNegative(heatingEmissionLoss, conditionedDistributionLoss, conditionedStorageLoss);

    public static double Eq21RecoverableDhwLosses(
        double recoverableEmission,
        double recoverableDistribution,
        double recoverableStorage,
        double recoverableGeneration)
    {
        return SumNonNegative(recoverableEmission, recoverableDistribution, recoverableStorage, recoverableGeneration);
    }

    public static double Eq34DhwBranchCoolingLoss(double branchLengthMetres, double heatEmissionWattsPerMetre, double usageDays, double operatingHoursPerDay)
    {
        RequireNonNegative(branchLengthMetres, nameof(branchLengthMetres));
        RequireNonNegative(heatEmissionWattsPerMetre, nameof(heatEmissionWattsPerMetre));
        RequireNonNegative(usageDays, nameof(usageDays));
        RequireNonNegative(operatingHoursPerDay, nameof(operatingHoursPerDay));
        return branchLengthMetres * heatEmissionWattsPerMetre * usageDays * operatingHoursPerDay / 1000.0;
    }

    /// <summary>H 5056-1 equation (1): monthly mean temperature in unheated/unconditioned rooms.</summary>
    public static double Eq1UnconditionedRoomTemperature(
        double monthlyOutdoorTemperatureCelsius,
        double conditionedHeatingSetpointCelsius)
    {
        RequireFinite(monthlyOutdoorTemperatureCelsius, nameof(monthlyOutdoorTemperatureCelsius));
        RequireFinite(conditionedHeatingSetpointCelsius, nameof(conditionedHeatingSetpointCelsius));
        return 0.5 * (monthlyOutdoorTemperatureCelsius + conditionedHeatingSetpointCelsius);
    }

    /// <summary>H 5056-1 equation (2): monthly mean heating-circuit temperature.</summary>
    public static double Eq2MeanHeatingCircuitTemperature(
        double monthlyFlowTemperatureCelsius,
        double monthlyReturnTemperatureCelsius)
    {
        RequireFinite(monthlyFlowTemperatureCelsius, nameof(monthlyFlowTemperatureCelsius));
        RequireFinite(monthlyReturnTemperatureCelsius, nameof(monthlyReturnTemperatureCelsius));
        return 0.5 * (monthlyFlowTemperatureCelsius + monthlyReturnTemperatureCelsius);
    }

    /// <summary>H 5056-1 equations (3)/(4): monthly return/flow temperature for sliding operation.</summary>
    public static double Eq3Or4SlidingCircuitTemperature(
        double heatingCircuitLoad,
        double emitterExponent,
        double designCircuitTemperatureCelsius,
        double minimumCircuitTemperatureCelsius,
        double conditionedHeatingSetpointCelsius)
    {
        RequireNonNegative(heatingCircuitLoad, nameof(heatingCircuitLoad));
        RequirePositive(emitterExponent, nameof(emitterExponent));
        RequireFinite(designCircuitTemperatureCelsius, nameof(designCircuitTemperatureCelsius));
        RequireFinite(minimumCircuitTemperatureCelsius, nameof(minimumCircuitTemperatureCelsius));
        RequireFinite(conditionedHeatingSetpointCelsius, nameof(conditionedHeatingSetpointCelsius));
        return Math.Pow(heatingCircuitLoad, 1.0 / emitterExponent)
               * (designCircuitTemperatureCelsius - minimumCircuitTemperatureCelsius)
               + conditionedHeatingSetpointCelsius;
    }

    /// <summary>
    /// H 5056-1 equation (5). The printed 2025 equation uses θ_ed both for the heating-limit
    /// temperature and elsewhere for monthly outdoor temperature. This implementation binds the
    /// numerator/denominator θ_ed to the equation-(6) heating-limit temperature explicitly.
    /// </summary>
    public static double Eq5HeatingCircuitLoad(
        double heatingLimitTemperatureCelsius,
        double monthlyOutdoorTemperatureCelsius,
        double normalOutdoorTemperatureCelsius)
    {
        RequireFinite(heatingLimitTemperatureCelsius, nameof(heatingLimitTemperatureCelsius));
        RequireFinite(monthlyOutdoorTemperatureCelsius, nameof(monthlyOutdoorTemperatureCelsius));
        RequireFinite(normalOutdoorTemperatureCelsius, nameof(normalOutdoorTemperatureCelsius));
        var denominator = heatingLimitTemperatureCelsius - normalOutdoorTemperatureCelsius;
        if (Math.Abs(denominator) <= 1e-12)
            throw new InvalidOperationException("H 5056-1 equation (5) denominator is numerically zero.");
        return Math.Max(0.0, (heatingLimitTemperatureCelsius - monthlyOutdoorTemperatureCelsius) / denominator);
    }

    /// <summary>H 5056-1 equation (6): heating-limit temperature for one month.</summary>
    public static double Eq6HeatingLimitTemperature(
        double conditionedHeatingSetpointCelsius,
        double timeConstantHours,
        double monthlyHeatGainsKilowattHours,
        double recoverableDhwLossesKilowattHours,
        double totalBuildingConductanceWattsPerKelvin,
        double calendarDays)
    {
        RequireFinite(conditionedHeatingSetpointCelsius, nameof(conditionedHeatingSetpointCelsius));
        RequireNonNegative(timeConstantHours, nameof(timeConstantHours));
        RequireNonNegative(monthlyHeatGainsKilowattHours, nameof(monthlyHeatGainsKilowattHours));
        RequireNonNegative(recoverableDhwLossesKilowattHours, nameof(recoverableDhwLossesKilowattHours));
        RequirePositive(totalBuildingConductanceWattsPerKelvin, nameof(totalBuildingConductanceWattsPerKelvin));
        RequirePositive(calendarDays, nameof(calendarDays));
        var numerator = (15.0 + timeConstantHours)
                        * (monthlyHeatGainsKilowattHours + recoverableDhwLossesKilowattHours);
        var denominator = (30.0 + timeConstantHours)
                          * totalBuildingConductanceWattsPerKelvin * 1e-3 * 24.0 * calendarDays;
        return conditionedHeatingSetpointCelsius - numerator / denominator;
    }

    /// <summary>H 5056-1 equation (7): mean heating-circuit temperature for constant operation.</summary>
    public static double Eq7ConstantMeanHeatingCircuitTemperature(
        double designFlowTemperatureCelsius,
        double designReturnTemperatureCelsius) =>
        Eq2MeanHeatingCircuitTemperature(designFlowTemperatureCelsius, designReturnTemperatureCelsius);

    /// <summary>H 5056-1 equation (64): monthly room-heating emission loss.</summary>
    public static double Eq64MonthlyHeatingEmissionLoss(
        double specificEmissionLossWattsPerSquareMetre,
        double heatingDays,
        double dailyHeatingOperatingHours,
        double referenceFloorAreaSquareMetres)
    {
        RequireNonNegative(specificEmissionLossWattsPerSquareMetre, nameof(specificEmissionLossWattsPerSquareMetre));
        RequireNonNegative(heatingDays, nameof(heatingDays));
        RequireNonNegative(dailyHeatingOperatingHours, nameof(dailyHeatingOperatingHours));
        RequirePositive(referenceFloorAreaSquareMetres, nameof(referenceFloorAreaSquareMetres));
        return specificEmissionLossWattsPerSquareMetre * heatingDays * dailyHeatingOperatingHours * referenceFloorAreaSquareMetres / 1000.0;
    }

    /// <summary>H 5056-1 equation (65): Tables 22, 23 and 24 specific-loss sum.</summary>
    public static double Eq65SpecificHeatingEmissionLoss(
        double controlLossWattsPerSquareMetre,
        double emitterLossWattsPerSquareMetre,
        double accountingLossWattsPerSquareMetre)
    {
        return SumNonNegative(controlLossWattsPerSquareMetre, emitterLossWattsPerSquareMetre, accountingLossWattsPerSquareMetre);
    }

    /// <summary>H 5056-1 equation (28): monthly domestic-hot-water emission loss.</summary>
    public static double Eq28MonthlyDhwEmissionLoss(
        double fittingLossWattsPerSquareMetre,
        double accountingLossWattsPerSquareMetre,
        double referenceFloorAreaSquareMetres,
        double usageDays,
        double dailyOperatingHours)
    {
        RequireNonNegative(fittingLossWattsPerSquareMetre, nameof(fittingLossWattsPerSquareMetre));
        RequireNonNegative(accountingLossWattsPerSquareMetre, nameof(accountingLossWattsPerSquareMetre));
        RequirePositive(referenceFloorAreaSquareMetres, nameof(referenceFloorAreaSquareMetres));
        RequireNonNegative(usageDays, nameof(usageDays));
        RequireNonNegative(dailyOperatingHours, nameof(dailyOperatingHours));
        return (fittingLossWattsPerSquareMetre + accountingLossWattsPerSquareMetre)
               * referenceFloorAreaSquareMetres * usageDays * dailyOperatingHours / 1000.0;
    }

    /// <summary>H 5056-1 equation (29): monthly domestic-hot-water distribution loss.</summary>
    public static double Eq29MonthlyDhwDistributionLoss(
        double conditionedPipeEquivalentPowerWatts,
        double unconditionedPipeEquivalentPowerWatts,
        double usageDays,
        double dailyOperatingHours,
        double branchTemperatureChangeLossKilowattHours)
    {
        RequireNonNegative(conditionedPipeEquivalentPowerWatts, nameof(conditionedPipeEquivalentPowerWatts));
        RequireNonNegative(unconditionedPipeEquivalentPowerWatts, nameof(unconditionedPipeEquivalentPowerWatts));
        RequireNonNegative(usageDays, nameof(usageDays));
        RequireNonNegative(dailyOperatingHours, nameof(dailyOperatingHours));
        RequireNonNegative(branchTemperatureChangeLossKilowattHours, nameof(branchTemperatureChangeLossKilowattHours));
        return EffectiveEpbThermalEquations.HeatingPipeEnergyKwh(
            conditionedPipeEquivalentPowerWatts, unconditionedPipeEquivalentPowerWatts,
            usageDays, dailyOperatingHours) + branchTemperatureChangeLossKilowattHours;
    }

    public static double Eq30DhwTemperatureDifferenceConditioned(double meanPipeTemperatureCelsius, double conditionedTemperatureCelsius)
    {
        RequireFinite(meanPipeTemperatureCelsius, nameof(meanPipeTemperatureCelsius));
        RequireFinite(conditionedTemperatureCelsius, nameof(conditionedTemperatureCelsius));
        return Math.Max(0.0, meanPipeTemperatureCelsius - conditionedTemperatureCelsius);
    }

    public static double Eq31DhwTemperatureDifferenceUnconditioned(double meanPipeTemperatureCelsius, double unconditionedTemperatureCelsius)
    {
        RequireFinite(meanPipeTemperatureCelsius, nameof(meanPipeTemperatureCelsius));
        RequireFinite(unconditionedTemperatureCelsius, nameof(unconditionedTemperatureCelsius));
        return Math.Max(0.0, meanPipeTemperatureCelsius - unconditionedTemperatureCelsius);
    }

    /// <summary>H 5056-1 equation (32): conditioned DHW-pipe equivalent heat emission.</summary>
    public static double Eq32ConditionedDhwPipeEquivalentPower(
        double temperatureDifferenceKelvin,
        double distributionLengthMetres, double distributionHeatEmissionWattsPerMetreKelvin,
        double circulationDistributionLengthMetres, double circulationDistributionHeatEmissionWattsPerMetreKelvin,
        double distributionEquivalentLengthFactor,
        double riserLengthMetres, double riserHeatEmissionWattsPerMetreKelvin,
        double circulationRiserLengthMetres, double circulationRiserHeatEmissionWattsPerMetreKelvin,
        double riserEquivalentLengthFactor)
    {
        ValidatePipeTerm(temperatureDifferenceKelvin, nameof(temperatureDifferenceKelvin));
        return EffectiveEpbDistributionPumpEquations.PipeZoneHeatFlowW(temperatureDifferenceKelvin,
            (ValidatedPipeProduct(distributionLengthMetres, distributionHeatEmissionWattsPerMetreKelvin, 1.0)
             + ValidatedPipeProduct(circulationDistributionLengthMetres, circulationDistributionHeatEmissionWattsPerMetreKelvin, 1.0))
            * distributionEquivalentLengthFactor,
            (ValidatedPipeProduct(riserLengthMetres, riserHeatEmissionWattsPerMetreKelvin, 1.0)
             + ValidatedPipeProduct(circulationRiserLengthMetres, circulationRiserHeatEmissionWattsPerMetreKelvin, 1.0))
            * riserEquivalentLengthFactor);
    }

    /// <summary>H 5056-1 equation (33): unconditioned DHW-pipe equivalent heat emission.</summary>
    public static double Eq33UnconditionedDhwPipeEquivalentPower(
        double temperatureDifferenceKelvin,
        double distributionLengthMetres, double distributionHeatEmissionWattsPerMetreKelvin,
        double circulationDistributionLengthMetres, double circulationDistributionHeatEmissionWattsPerMetreKelvin,
        double distributionEquivalentLengthFactor,
        double riserLengthMetres, double riserHeatEmissionWattsPerMetreKelvin,
        double circulationRiserLengthMetres, double circulationRiserHeatEmissionWattsPerMetreKelvin,
        double riserEquivalentLengthFactor) =>
        Eq32ConditionedDhwPipeEquivalentPower(temperatureDifferenceKelvin,
            distributionLengthMetres, distributionHeatEmissionWattsPerMetreKelvin,
            circulationDistributionLengthMetres, circulationDistributionHeatEmissionWattsPerMetreKelvin,
            distributionEquivalentLengthFactor, riserLengthMetres, riserHeatEmissionWattsPerMetreKelvin,
            circulationRiserLengthMetres, circulationRiserHeatEmissionWattsPerMetreKelvin, riserEquivalentLengthFactor);

    /// <summary>H 5056-1 equation (34): monthly branch-line temperature-change loss.</summary>
    public static double Eq34MonthlyDhwBranchTemperatureChangeLoss(
        double branchLengthMetres, double branchLossWattsPerMetre, double usageDays, double dailyOperatingHours)
    {
        RequireNonNegative(branchLengthMetres, nameof(branchLengthMetres));
        RequireNonNegative(branchLossWattsPerMetre, nameof(branchLossWattsPerMetre));
        RequireNonNegative(usageDays, nameof(usageDays));
        RequireNonNegative(dailyOperatingHours, nameof(dailyOperatingHours));
        return EffectiveEpbDistributionPumpEquations.PipeSegmentSignedEnergyKwh(branchLossWattsPerMetre,
            branchLengthMetres, 0.0, 1.0, usageDays * dailyOperatingHours);
    }

    /// <summary>H 5056-1 equation (35): monthly DHW-storage loss.</summary>
    public static double Eq35MonthlyDhwStorageLoss(
        double dailyStandbyLossKilowattHoursPerDay,
        double connectionLossWattsPerKelvin,
        double storageTemperatureDifferenceKelvin,
        double calendarDays,
        double testTemperatureDifferenceKelvin = 45.0)
    {
        RequireNonNegative(dailyStandbyLossKilowattHoursPerDay, nameof(dailyStandbyLossKilowattHoursPerDay));
        RequireNonNegative(connectionLossWattsPerKelvin, nameof(connectionLossWattsPerKelvin));
        RequireNonNegative(storageTemperatureDifferenceKelvin, nameof(storageTemperatureDifferenceKelvin));
        RequireNonNegative(calendarDays, nameof(calendarDays));
        RequirePositive(testTemperatureDifferenceKelvin, nameof(testTemperatureDifferenceKelvin));
        return StorageStandingLoss(dailyStandbyLossKilowattHoursPerDay,connectionLossWattsPerKelvin,
            storageTemperatureDifferenceKelvin,calendarDays,testTemperatureDifferenceKelvin);
    }

    public static double Eq36DhwStorageTemperatureDifference(double meanStorageTemperatureCelsius, double roomTemperatureCelsius)
    {
        RequireFinite(meanStorageTemperatureCelsius, nameof(meanStorageTemperatureCelsius));
        RequireFinite(roomTemperatureCelsius, nameof(roomTemperatureCelsius));
        return Math.Max(0.0, meanStorageTemperatureCelsius - roomTemperatureCelsius);
    }

    public static double Eq40BoilerOperatingLoss(double nominalPowerKilowatts, double higherToLowerHeatingValueFactor, double efficiencyAtFullLoad, double runtimeHours)
    {
        RequireNonNegative(nominalPowerKilowatts, nameof(nominalPowerKilowatts));
        RequirePositive(higherToLowerHeatingValueFactor, nameof(higherToLowerHeatingValueFactor));
        RequirePositive(efficiencyAtFullLoad, nameof(efficiencyAtFullLoad));
        RequireNonNegative(runtimeHours, nameof(runtimeHours));
        return nominalPowerKilowatts * (higherToLowerHeatingValueFactor / efficiencyAtFullLoad - 1.0) * runtimeHours;
    }

    /// <summary>H 5056-1 equation (66): monthly room-heating distribution loss.</summary>
    public static double Eq66MonthlyHeatingDistributionLoss(
        double conditionedPipeEquivalentPowerWatts,
        double unconditionedPipeEquivalentPowerWatts,
        double heatingDays,
        double dailyHeatingOperatingHours)
    {
        RequireNonNegative(conditionedPipeEquivalentPowerWatts, nameof(conditionedPipeEquivalentPowerWatts));
        RequireNonNegative(unconditionedPipeEquivalentPowerWatts, nameof(unconditionedPipeEquivalentPowerWatts));
        RequireNonNegative(heatingDays, nameof(heatingDays));
        RequireNonNegative(dailyHeatingOperatingHours, nameof(dailyHeatingOperatingHours));
        // The national Eq.(66) entrypoint now delegates the dimensionally exact
        // W*h -> kWh operation to the single EPB core. Eq.(67)-(70) retain their
        // own source-approved national parameterisation upstream.
        return EffectiveEpbThermalEquations.HeatingPipeEnergyKwh(
            conditionedPipeEquivalentPowerWatts, unconditionedPipeEquivalentPowerWatts,
            heatingDays, dailyHeatingOperatingHours);
    }

    /// <summary>H 5056-1 equation (67): equivalent pipe heat emission in conditioned rooms.</summary>
    public static double Eq67ConditionedHeatingPipeEquivalentPower(
        double conditionedTemperatureDifferenceKelvin,
        double distributionLengthMetres,
        double distributionHeatEmissionWattsPerMetreKelvin,
        double distributionCorrection,
        double riserLengthMetres,
        double riserHeatEmissionWattsPerMetreKelvin,
        double riserCorrection,
        double branchLengthMetres,
        double branchHeatEmissionWattsPerMetreKelvin,
        double branchCorrection)
    {
        ValidatePipeTerm(conditionedTemperatureDifferenceKelvin, nameof(conditionedTemperatureDifferenceKelvin));
        return EffectiveEpbDistributionPumpEquations.PipeZoneHeatFlowW(conditionedTemperatureDifferenceKelvin,
            ValidatedPipeProduct(distributionLengthMetres, distributionHeatEmissionWattsPerMetreKelvin, distributionCorrection),
            ValidatedPipeProduct(riserLengthMetres, riserHeatEmissionWattsPerMetreKelvin, riserCorrection),
            ValidatedPipeProduct(branchLengthMetres, branchHeatEmissionWattsPerMetreKelvin, branchCorrection));
    }

    /// <summary>H 5056-1 equation (68): equivalent pipe heat emission in unconditioned rooms.</summary>
    public static double Eq68UnconditionedHeatingPipeEquivalentPower(
        double unconditionedTemperatureDifferenceKelvin,
        double distributionLengthMetres,
        double distributionHeatEmissionWattsPerMetreKelvin,
        double distributionCorrection,
        double riserLengthMetres,
        double riserHeatEmissionWattsPerMetreKelvin,
        double riserCorrection)
    {
        ValidatePipeTerm(unconditionedTemperatureDifferenceKelvin, nameof(unconditionedTemperatureDifferenceKelvin));
        return EffectiveEpbDistributionPumpEquations.PipeZoneHeatFlowW(unconditionedTemperatureDifferenceKelvin,
            ValidatedPipeProduct(distributionLengthMetres, distributionHeatEmissionWattsPerMetreKelvin, distributionCorrection),
            ValidatedPipeProduct(riserLengthMetres, riserHeatEmissionWattsPerMetreKelvin, riserCorrection));
    }

    public static double Eq69HeatingTemperatureDifferenceConditioned(double meanHeatingCircuitTemperatureCelsius, double conditionedTemperatureCelsius)
    {
        RequireFinite(meanHeatingCircuitTemperatureCelsius, nameof(meanHeatingCircuitTemperatureCelsius));
        RequireFinite(conditionedTemperatureCelsius, nameof(conditionedTemperatureCelsius));
        return Math.Max(0.0, meanHeatingCircuitTemperatureCelsius - conditionedTemperatureCelsius);
    }

    public static double Eq70HeatingTemperatureDifferenceUnconditioned(double meanHeatingCircuitTemperatureCelsius, double unconditionedTemperatureCelsius)
    {
        RequireFinite(meanHeatingCircuitTemperatureCelsius, nameof(meanHeatingCircuitTemperatureCelsius));
        RequireFinite(unconditionedTemperatureCelsius, nameof(unconditionedTemperatureCelsius));
        return Math.Max(0.0, meanHeatingCircuitTemperatureCelsius - unconditionedTemperatureCelsius);
    }

    public static double Eq76DefaultHeatingBoilerNominalPowerKilowatts(
        double transmissionConductanceWattsPerKelvin,
        double ventilationConductanceWattsPerKelvin,
        double conditionedTemperatureCelsius,
        double normalOutdoorTemperatureCelsius)
    {
        return (transmissionConductanceWattsPerKelvin + ventilationConductanceWattsPerKelvin)
               * (conditionedTemperatureCelsius - normalOutdoorTemperatureCelsius) / 1000.0;
    }

    public static double Eq77HeatingBoilerOperatingLoss(double nominalPowerKilowatts, double higherToLowerHeatingValueFactor, double efficiencyAtFullLoad, double runtimeHours) =>
        Eq40BoilerOperatingLoss(nominalPowerKilowatts, higherToLowerHeatingValueFactor, efficiencyAtFullLoad, runtimeHours);

    public static double Eq78HeatingBoilerStandbyLoss(double nominalPowerKilowatts, double standbyLossFraction, double standbyHours)
    {
        RequireNonNegative(nominalPowerKilowatts, nameof(nominalPowerKilowatts));
        RequireNonNegative(standbyLossFraction, nameof(standbyLossFraction));
        RequireNonNegative(standbyHours, nameof(standbyHours));
        return nominalPowerKilowatts * standbyLossFraction * standbyHours;
    }

    public static double Eq79HeatingBoilerRuntimeHours(double heatToBeProvidedKilowattHours, double nominalPowerKilowatts)
    {
        RequireNonNegative(heatToBeProvidedKilowattHours, nameof(heatToBeProvidedKilowattHours));
        RequirePositive(nominalPowerKilowatts, nameof(nominalPowerKilowatts));
        return heatToBeProvidedKilowattHours / nominalPowerKilowatts;
    }

    /// <summary>H 5056-1:2025 §7.5.3 Eq.(54): direct electrical DHW only (not a heat pump).</summary>
    public static double Eq54DirectElectricDhwGenerationLoss(double heatToBeProvidedKilowattHours)
    {
        RequireNonNegative(heatToBeProvidedKilowattHours, nameof(heatToBeProvidedKilowattHours));
        return 0.005 * heatToBeProvidedKilowattHours;
    }

    public static double Eq95DirectElectricGenerationLoss(double heatToBeProvidedKilowattHours)
    {
        RequireNonNegative(heatToBeProvidedKilowattHours, nameof(heatToBeProvidedKilowattHours));
        return 0.005 * heatToBeProvidedKilowattHours;
    }

    public static double Eq96InfraredGenerationLoss(double heatToBeProvidedKilowattHours, double infraredCorrectionFactor)
    {
        RequireNonNegative(heatToBeProvidedKilowattHours, nameof(heatToBeProvidedKilowattHours));
        RequirePositive(infraredCorrectionFactor, nameof(infraredCorrectionFactor));
        return ((infraredCorrectionFactor - 1.0) + 0.005) * heatToBeProvidedKilowattHours;
    }

    public static double Eq101CombinedRequiredHeat(double heatingRequired, double dhwRequired) =>
        SumNonNegative(heatingRequired, dhwRequired);

    public static double Eq103CombinedNominalPowerStorage(double nominalHeatingPowerKilowatts, double nominalDhwPowerKilowatts) =>
        SumNonNegative(nominalHeatingPowerKilowatts, nominalDhwPowerKilowatts);

    /// <summary>H 5056-1 equation (114): monthly mean combined-boiler temperature.</summary>
    public static double Eq114CombinedBoilerMeanTemperature(
        double meanHeatingCircuitTemperatureCelsius,
        double dhwTemperatureBasisCelsius,
        double dhwShare)
    {
        RequireFinite(meanHeatingCircuitTemperatureCelsius, nameof(meanHeatingCircuitTemperatureCelsius));
        RequireFinite(dhwTemperatureBasisCelsius, nameof(dhwTemperatureBasisCelsius));
        RequireFraction(dhwShare, nameof(dhwShare));
        return Math.Max(40.0, meanHeatingCircuitTemperatureCelsius
                              + (dhwTemperatureBasisCelsius - meanHeatingCircuitTemperatureCelsius) * dhwShare);
    }


    public static double Eq104CombinedNominalPowerHeatExchanger(double nominalHeatingPowerKilowatts, double nominalDhwPowerKilowatts, double heatExchangerPowerKilowatts) =>
        Math.Max(Eq103CombinedNominalPowerStorage(nominalHeatingPowerKilowatts, nominalDhwPowerKilowatts), heatExchangerPowerKilowatts);

    public static double Eq105CombinedBoilerOperatingLoss(double combinedNominalPowerKilowatts, double higherToLowerHeatingValueFactor, double efficiencyAtFullLoad, double runtimeHours) =>
        Eq40BoilerOperatingLoss(combinedNominalPowerKilowatts, higherToLowerHeatingValueFactor, efficiencyAtFullLoad, runtimeHours);


    /// <summary>H 5056-1 equation (74), reduced to the static water-heating terms represented by this module.</summary>
    public static double Eq74RequiredHeatingEnergy(
        double transferLossesTimesHeatingFraction,
        double emissionLosses,
        double distributionLosses,
        double storageLosses,
        double solarHeatingYield,
        double environmentalYield,
        double utilizationFactor,
        double baseGainsTimesHeatingFraction,
        double recoverableHeatingLosses,
        double recoverableDhwLosses,
        double recoverableSolarLosses = 0.0,
        double recoverableAirHeatingLosses = 0.0,
        double airHeatingLosses = 0.0,
        double directElectricHeating = 0.0,
        double directAirHeatingSupply = 0.0)
    {
        RequireFraction(utilizationFactor, nameof(utilizationFactor));
        RequireNonNegative(airHeatingLosses, nameof(airHeatingLosses));
        RequireNonNegative(directElectricHeating, nameof(directElectricHeating));
        RequireNonNegative(directAirHeatingSupply, nameof(directAirHeatingSupply));
        var value = SumNonNegative(transferLossesTimesHeatingFraction, emissionLosses, distributionLosses, storageLosses, airHeatingLosses)
                    - SumNonNegative(solarHeatingYield, environmentalYield, directElectricHeating, directAirHeatingSupply)
                    - utilizationFactor * SumNonNegative(baseGainsTimesHeatingFraction, recoverableHeatingLosses,
                        recoverableDhwLosses, recoverableSolarLosses, recoverableAirHeatingLosses);
        return Math.Max(0.0, value);
    }

    /// <summary>H 5056-1:2025 Eq. (127), required heat before heat-pump conversion.
    /// Eq. (19)/section 6.2 explicitly excludes auxiliary-energy gains. Eq. (22)-(24)
    /// recovery receipts are not extra gains here. For this boundary Eq. (74) has the
    /// same terms with no environmental yield or direct-electric heating deduction.</summary>
    public static double Eq127RequiredHeatPumpSpaceHeat(
        double transferLossesTimesHeatingFraction, double emissionLosses, double distributionLosses,
        double storageLosses, double solarHeatingYield, double utilizationFactor,
        double baseGainsTimesHeatingFraction, double recoverableHeatingLosses,
        double recoverableDhwLosses, double recoverableSolarLosses, double recoverableAirHeatingLosses,
        double airHeatingLosses, double directAirHeatingSupply) =>
        Eq74RequiredHeatingEnergy(transferLossesTimesHeatingFraction, emissionLosses, distributionLosses,
            storageLosses, solarHeatingYield, 0.0, utilizationFactor, baseGainsTimesHeatingFraction,
            recoverableHeatingLosses, recoverableDhwLosses, recoverableSolarLosses,
            recoverableAirHeatingLosses, airHeatingLosses, directAirHeatingSupply: directAirHeatingSupply);

    /// <summary>Eq. (22): recovered heat receipt, not a second space-heating gain.</summary>
    public static double Eq22HeatingPumpRecoveredHeat(double heatingDistributionPumpAuxiliary) =>
        0.5 * SumNonNegative(heatingDistributionPumpAuxiliary);

    /// <summary>Eq. (23): input must already belong to the heating period. No runtime is inferred.</summary>
    public static double Eq23DhwPumpRecoveredHeat(double dhwDistributionPumpAuxiliaryWithinHeatingPeriod) =>
        0.5 * SumNonNegative(dhwDistributionPumpAuxiliaryWithinHeatingPeriod);

    /// <summary>Eq. (24): combines the two recovery receipts without posting them to Eq. (19)/(127).</summary>
    public static double Eq24CombinedPumpRecoveredHeat(double heatingRecoveredHeat, double dhwRecoveredHeat) =>
        SumNonNegative(heatingRecoveredHeat, dhwRecoveredHeat);

    /// <summary>H 5056-1 equation (38) with zero HP drive electricity. For a post-HP residual, use Eq74Or38ResidualAfterHeatPump on the Eq.143 pre-HP boundary.</summary>
    public static double Eq38RequiredDhwEnergy(
        double usefulDhw,
        double emissionLosses,
        double distributionLosses,
        double storageLosses,
        double solarDhwYield,
        double environmentalYield,
        double dhwDistributionAuxiliary = 0.0,
        double dhwHeatExchangerAuxiliary = 0.0)
    {
        var value = SumNonNegative(usefulDhw, emissionLosses, distributionLosses, storageLosses)
                    - SumNonNegative(solarDhwYield, environmentalYield)
                    - 0.5 * SumNonNegative(dhwDistributionAuxiliary, dhwHeatExchangerAuxiliary);
        return Math.Max(0.0, value);
    }

    /// <summary>Eq. (74)/(38), expressed using the corresponding pre-HP heat boundary
    /// Eq. (127)/(143). The symbols Qel,H and Qel,TW are HP drive electricity (p.18),
    /// not an additional direct-electric heater. Validate the delivered-heat balance before
    /// applying the nonnegative numerical boundary. Existing zero-HP callers are unchanged.
    /// This residual is not the pre-dispatch load to which a bivalence share may be reapplied.
    /// </summary>
    public static double Eq74Or38ResidualAfterHeatPump(double requiredBeforeHp,double environmentalYield,double heatPumpDriveElectricity)
    {
        if(new[]{requiredBeforeHp,environmentalYield,heatPumpDriveElectricity}.Any(v=>!double.IsFinite(v)||v<0))
            throw new InvalidOperationException("B11K: nonnegative finite service quantities required");
        var r=requiredBeforeHp-environmentalYield-heatPumpDriveElectricity;
        if(r < -1e-8) throw new InvalidOperationException("B11K: HP overdelivery cannot be concealed by clamping");
        return Math.Abs(r)<=1e-8?0:r;
    }

    /// <summary>Eq. (143): required heat for DHW heat pump, before environmental yield.
    /// Storage charging auxiliary is NOT a WV/WT recovery credit in this equation.</summary>
    public static double Eq143RequiredHeatPumpDhw(double usefulDhw,double emissionLosses,double distributionLosses,
        double storageLosses,double solarDhwYield,double dhwDistributionAuxiliary=0,double dhwHeatExchangerAuxiliary=0) =>
        Eq38RequiredDhwEnergy(usefulDhw,emissionLosses,distributionLosses,storageLosses,solarDhwYield,0,
            dhwDistributionAuxiliary,dhwHeatExchangerAuxiliary);

    /// <summary>H 5056-1 equations (325)-(327), with decimal logarithm and the table-valid 10-400 kW power range.</summary>
    public static (double Eta100, double Eta30, double QbbPb) Eq325To327BoilerDefaults(
        double nominalPowerKilowatts, double a, double b, double c, double d, double e, double f)
    {
        RequirePositive(nominalPowerKilowatts, nameof(nominalPowerKilowatts));
        var tablePower = Math.Clamp(nominalPowerKilowatts, 10.0, 400.0);
        var log = Math.Log10(tablePower);
        return ((a + b * log) / 100.0, (c + d * log) / 100.0, (e - f * log) / 100.0);
    }

    /// <summary>Equations (82)/(83) and (110)/(111): standby loss at operating temperature.</summary>
    public static double Eq82Or83StandbyLossFraction(double testStandbyLossFraction, double generatorMeanTemperatureCelsius, double roomTemperatureCelsius)
    {
        RequireNonNegative(testStandbyLossFraction, nameof(testStandbyLossFraction));
        RequireFinite(generatorMeanTemperatureCelsius, nameof(generatorMeanTemperatureCelsius));
        RequireFinite(roomTemperatureCelsius, nameof(roomTemperatureCelsius));
        return Math.Max(0.0, testStandbyLossFraction * (generatorMeanTemperatureCelsius - roomTemperatureCelsius) / 50.0);
    }

    /// <summary>Equations (87)/(88) and (115)/(116): modulating boiler monthly loss.</summary>
    public static double Eq87Or88ModulatingBoilerLoss(
        double nominalPowerKilowatts, double availableHours, double loadFactor,
        double higherToLowerHeatingValueFactor, double efficiencyAtFullLoad, double efficiencyAtThirtyPercent,
        double standbyLossFractionAtOperatingConditions)
    {
        RequireNonNegative(nominalPowerKilowatts, nameof(nominalPowerKilowatts));
        RequireNonNegative(availableHours, nameof(availableHours));
        RequireFraction(Math.Clamp(loadFactor, 0.0, 1.0), nameof(loadFactor));
        RequirePositive(higherToLowerHeatingValueFactor, nameof(higherToLowerHeatingValueFactor));
        RequirePositive(efficiencyAtFullLoad, nameof(efficiencyAtFullLoad));
        RequirePositive(efficiencyAtThirtyPercent, nameof(efficiencyAtThirtyPercent));
        RequireNonNegative(standbyLossFractionAtOperatingConditions, nameof(standbyLossFractionAtOperatingConditions));
        var fLoad = Math.Clamp(loadFactor, 0.0, 1.0);
        double bracket;
        if (fLoad > 0.3)
        {
            bracket = (fLoad - 0.3) / 0.7
                      * (higherToLowerHeatingValueFactor / efficiencyAtFullLoad
                         - 0.3 * higherToLowerHeatingValueFactor / efficiencyAtThirtyPercent - 0.7)
                      + 0.3 * higherToLowerHeatingValueFactor / efficiencyAtThirtyPercent - 0.3;
        }
        else
        {
            bracket = fLoad * (higherToLowerHeatingValueFactor / efficiencyAtThirtyPercent - 1.0
                               - standbyLossFractionAtOperatingConditions / 0.3)
                      + standbyLossFractionAtOperatingConditions;
        }
        return Math.Max(0.0, nominalPowerKilowatts * availableHours * bracket);
    }

    public static double Eq91Or117LoadFactor(double requiredHeatKilowattHours, double availableHours, double nominalPowerKilowatts)
    {
        RequireNonNegative(requiredHeatKilowattHours, nameof(requiredHeatKilowattHours));
        RequireNonNegative(availableHours, nameof(availableHours));
        RequirePositive(nominalPowerKilowatts, nameof(nominalPowerKilowatts));
        return availableHours <= 0.0 ? 0.0 : Math.Min(1.0, requiredHeatKilowattHours / (availableHours * nominalPowerKilowatts));
    }

    /// <summary>Equations (79)/(80)/(107)/(108): monthly generator runtime.</summary>
    public static double Eq79Or107GeneratorRuntimeHours(double requiredHeatKilowattHours, double nominalPowerKilowatts)
    {
        RequireNonNegative(requiredHeatKilowattHours, nameof(requiredHeatKilowattHours));
        RequirePositive(nominalPowerKilowatts, nameof(nominalPowerKilowatts));
        return requiredHeatKilowattHours / nominalPowerKilowatts;
    }

    /// <summary>Equation (81): monthly standby duration for separate space-heating generation.</summary>
    public static double Eq81HeatingStandbyHours(double monthlyHeatingDays, double dailyHeatingHours, double runtimeHours)
    {
        RequireNonNegative(monthlyHeatingDays, nameof(monthlyHeatingDays));
        RequireNonNegative(dailyHeatingHours, nameof(dailyHeatingHours));
        RequireNonNegative(runtimeHours, nameof(runtimeHours));
        return Math.Max(0.0, monthlyHeatingDays * dailyHeatingHours - runtimeHours);
    }

    /// <summary>Equation (109): monthly standby duration for combined heating/DHW generation.</summary>
    public static double Eq109CombinedStandbyHours(double monthlyUsageDays, double monthlyHeatingDays, double runtimeHours)
    {
        RequireNonNegative(monthlyUsageDays, nameof(monthlyUsageDays));
        RequireNonNegative(monthlyHeatingDays, nameof(monthlyHeatingDays));
        RequireNonNegative(runtimeHours, nameof(runtimeHours));
        return Math.Max(0.0, Math.Max(monthlyUsageDays, monthlyHeatingDays) * 24.0 - runtimeHours);
    }

    /// <summary>H5056-1:2025 Table 35 p.53. Apply the 0.5 upper bound after interpolation.
    /// Zero bridge retains the existing limiting-row convention; this does not authorize
    /// substituting Table 35 for Table 19 or changing the Eq.(53)/(93) power or storage basis.</summary>
    public static double Table35HeatingCyclingFactor(double referenceFloorAreaSquareMetres, double storageBridgeMinutes)
    {
        RequirePositive(referenceFloorAreaSquareMetres, nameof(referenceFloorAreaSquareMetres));
        RequireNonNegative(storageBridgeMinutes, nameof(storageBridgeMinutes));
        if (storageBridgeMinutes > 15.0) return 0.0;
        var baseFactor = 150.0 / Math.Pow(1.25 * referenceFloorAreaSquareMetres, 0.90);
        var interpolation = storageBridgeMinutes > 5.0 ? (15.0 - storageBridgeMinutes) / 10.0 : 1.0;
        return Math.Min(0.5, baseFactor * interpolation);
    }

    /// <summary>Compatibility alias for B8C/B8D callers; Table 35 arithmetic is now canonical.</summary>
    public static double Table35HeatingCyclingFactorWithFinalCap(double referenceFloorAreaSquareMetres, double storageBridgeMinutes) =>
        Table35HeatingCyclingFactor(referenceFloorAreaSquareMetres, storageBridgeMinutes);

    /// <summary>Table 19 p.42. Apply 0.8 after interpolation; zero bridge retains the existing limiting-row convention.</summary>
    public static double Table19DhwCyclingFactor(double referenceFloorAreaSquareMetres, double storageBridgeMinutes)
    {
        RequirePositive(referenceFloorAreaSquareMetres, nameof(referenceFloorAreaSquareMetres));
        RequireNonNegative(storageBridgeMinutes, nameof(storageBridgeMinutes));
        if (storageBridgeMinutes > 20.0) return 0.0;
        var baseFactor = 5.0 / Math.Pow(1.25 * referenceFloorAreaSquareMetres, 0.35);
        var interpolation = storageBridgeMinutes >= 5.0 ? (20.0 - storageBridgeMinutes) / 15.0 : 1.0;
        return Math.Min(0.8, baseFactor * interpolation);
    }

    public static double Eq53Or93StorageBridgeMinutes(double storageVolumeLitres, double nominalPowerKilowatts)
    {
        RequireNonNegative(storageVolumeLitres, nameof(storageVolumeLitres));
        RequirePositive(nominalPowerKilowatts, nameof(nominalPowerKilowatts));
        return storageVolumeLitres * 7.0 * 60.0 / (nominalPowerKilowatts * 860.0);
    }

    public static double Eq92HeatingCyclingLoss(double carrierFactor, double unusableOverheatFactor, double cyclingFactor,
        double monthlyHeatingDays, double annualHeatingDays, double annualRequiredHeatingEnergy)
    {
        RequireNonNegative(monthlyHeatingDays, nameof(monthlyHeatingDays));
        RequireNonNegative(annualHeatingDays, nameof(annualHeatingDays));
        RequireNonNegative(annualRequiredHeatingEnergy, nameof(annualRequiredHeatingEnergy));
        return annualHeatingDays <= 0.0 ? 0.0 : carrierFactor * unusableOverheatFactor * cyclingFactor
               * monthlyHeatingDays / annualHeatingDays * annualRequiredHeatingEnergy;
    }

    public static double Eq52DhwCyclingLoss(double carrierFactor, double unusableOverheatFactor, double cyclingFactor, double requiredDhwEnergy) =>
        carrierFactor * unusableOverheatFactor * cyclingFactor * Math.Max(0.0, requiredDhwEnergy);

    /// <summary>
    /// Reconstructs the unweighted monthly heat that the room-heater/stove must provide for Eq. (94).
    /// The B 8110/H 5050 monthly heating-demand result already carries the H 5056 heating-period
    /// fraction fH. Eq. (94) uses Qh* as the heat supplied by the generator, so a partial heating month
    /// is unweighted before applying fEAZ and fA,R. A positive demand with fH = 0 is contradictory.
    /// </summary>
    public static double Eq94RoomHeaterQhStar(double monthlyHeatingDemand, double heatingPeriodFraction)
    {
        RequireNonNegative(monthlyHeatingDemand, nameof(monthlyHeatingDemand));
        RequireFraction(heatingPeriodFraction, nameof(heatingPeriodFraction));
        if (monthlyHeatingDemand <= 0.0) return 0.0;
        if (heatingPeriodFraction <= 0.0)
            throw new InvalidOperationException("EAW-H5056-EQ94-001: positive monthly heating demand cannot be unweighted when fH is zero.");
        return monthlyHeatingDemand / heatingPeriodFraction;
    }

    /// <summary>
    /// H 5050 integration reconciliation for the otherwise undefined positive-Qh/fH=0 state.
    /// The unweighting factor is set to one because no partial-month weighting can be recovered from
    /// a zero heating-period fraction. This route is enabled only by an explicit H 5050 scenario flag.
    /// </summary>
    public static double Eq94RoomHeaterQhStarForH5050IntegratedScenario(double monthlyHeatingDemand, double heatingPeriodFraction)
    {
        RequireNonNegative(monthlyHeatingDemand, nameof(monthlyHeatingDemand));
        RequireFraction(heatingPeriodFraction, nameof(heatingPeriodFraction));
        if (monthlyHeatingDemand <= 0.0) return 0.0;
        return heatingPeriodFraction <= 0.0 ? monthlyHeatingDemand : monthlyHeatingDemand / heatingPeriodFraction;
    }

    public static double Eq94RoomHeaterOrStoveLoss(double energyExpenditureFactor, double requiredHeatingEnergy) =>
        Math.Max(0.0, energyExpenditureFactor * requiredHeatingEnergy * 1.25);

    public static double Eq98Or121SecondaryHeatExchangerLoss(double requiredHeat) => 0.02 * Math.Max(0.0, requiredHeat);

    public static double Eq99TertiaryHeatingHeatExchangerLoss(double dailyStandbyLossWhPerKilowattDay, double transferPowerKilowatts, double heatingDays) =>
        Math.Max(0.0, dailyStandbyLossWhPerKilowattDay * transferPowerKilowatts * 45.0 * heatingDays / 1000.0);

    public static double Eq122TertiaryCombinedHeatExchangerLoss(double dailyStandbyLossWhPerKilowattDay, double transferPowerKilowatts, double availabilityDays) =>
        Math.Max(0.0, dailyStandbyLossWhPerKilowattDay * transferPowerKilowatts * 45.0 * availabilityDays / 1000.0);

    public static double Eq43DhwNominalPowerWithStorage(double referenceFloorAreaSquareMetres, double dailyDhwWhPerSquareMetre)
    {
        RequirePositive(referenceFloorAreaSquareMetres, nameof(referenceFloorAreaSquareMetres));
        RequireNonNegative(dailyDhwWhPerSquareMetre, nameof(dailyDhwWhPerSquareMetre));
        return 0.10 * Math.Pow(referenceFloorAreaSquareMetres / 1000.0 * dailyDhwWhPerSquareMetre / 0.036, 0.7);
    }

    public static double Eq44DhwNominalPowerWithoutStorage(double referenceFloorAreaSquareMetres, double dailyDhwWhPerSquareMetre) =>
        dailyDhwWhPerSquareMetre * referenceFloorAreaSquareMetres * 6.0 / 1000.0;

    public static double Table39To40HeatExchangerStandbyLoss(double transferPowerKilowatts, bool insulated)
    {
        RequireNonNegative(transferPowerKilowatts, nameof(transferPowerKilowatts));
        if (transferPowerKilowatts <= 35.0) return insulated ? 0.7 : 1.2;
        if (transferPowerKilowatts <= 100.0) return insulated ? 0.5 : 0.9;
        if (transferPowerKilowatts <= 300.0) return insulated ? 0.3 : 0.6;
        return insulated ? 0.2 : 0.4;
    }

    /// <summary>H 5056-1 10.1 allocation: useful solar heat is applied to DHW first, then to space heating.</summary>
    public static (double SolarDhw, double SolarHeating) Eq161To166AllocateSolarYield(double netSolarYield, double dhwNeedBeforeSolar, double heatingNeedBeforeSolar)
    {
        RequireNonNegative(netSolarYield, nameof(netSolarYield));
        RequireNonNegative(dhwNeedBeforeSolar, nameof(dhwNeedBeforeSolar));
        RequireNonNegative(heatingNeedBeforeSolar, nameof(heatingNeedBeforeSolar));
        var toDhw = Math.Min(netSolarYield, dhwNeedBeforeSolar);
        var remaining = Math.Max(0.0, netSolarYield - toDhw);
        return (toDhw, Math.Min(remaining, heatingNeedBeforeSolar));
    }

    /// <summary>H 5056-1 Eq. (167)-(172): useful solar heat is applied to space heating first, then DHW.</summary>
    public static (double SolarDhw, double SolarHeating) Eq167To172AllocateSolarYield(double netSolarYield, double heatingNeedBeforeSolar, double dhwNeedBeforeSolar)
    {
        RequireNonNegative(netSolarYield, nameof(netSolarYield));
        RequireNonNegative(heatingNeedBeforeSolar, nameof(heatingNeedBeforeSolar));
        RequireNonNegative(dhwNeedBeforeSolar, nameof(dhwNeedBeforeSolar));
        var toHeating = Math.Min(netSolarYield, heatingNeedBeforeSolar);
        var remaining = Math.Max(0.0, netSolarYield - toHeating);
        return (Math.Min(remaining, dhwNeedBeforeSolar), toHeating);
    }

    public static double Eq205ResidentialDemandBeforePv(double heatingEnergyDemand, double householdElectricityDemand) =>
        SumNonNegative(heatingEnergyDemand, householdElectricityDemand);

    public static double Eq206NonResidentialDemandBeforePv(double heatingEnergyDemand, double coolingEnergyDemand, double lightingEnergyDemand, double operatingElectricityDemand) =>
        SumNonNegative(heatingEnergyDemand, coolingEnergyDemand, lightingEnergyDemand, operatingElectricityDemand);

    public static double Eq207To208MaximumCoverableDemand(double demandBeforePv, double maximumCoverageFraction)
    {
        RequireNonNegative(demandBeforePv, nameof(demandBeforePv));
        RequireFraction(maximumCoverageFraction, nameof(maximumCoverageFraction));
        return demandBeforePv * maximumCoverageFraction;
    }

    public static double Eq209To210NetPvForCompensation(double grossPvForCompensation, double maximumCoverableDemand) =>
        Math.Min(Math.Max(0.0, grossPvForCompensation), Math.Max(0.0, maximumCoverableDemand));

    public static double Eq211To212DemandWithPv(double demandBeforePv, double netPvForCompensation) =>
        Math.Max(0.0, demandBeforePv - netPvForCompensation);

    public static bool Eq213To214EndEnergyCompliance(IEnumerable<double> monthlyDemandWithPv, double allowedAnnualFinalEnergy) =>
        SumFinite(monthlyDemandWithPv, nameof(monthlyDemandWithPv)) <= allowedAnnualFinalEnergy;

    public static double Eq223TotalMonthlyAuxiliaryEnergy(
        double heatingAuxiliary,
        double dhwAuxiliary,
        double mechanicalVentilationFanAuxiliary,
        double heatPumpAuxiliary,
        double solarAuxiliary) =>
        SumNonNegative(heatingAuxiliary, dhwAuxiliary, mechanicalVentilationFanAuxiliary, heatPumpAuxiliary, solarAuxiliary);

    public static double Eq224DhwAuxiliaryEnergy(
        double distributionAuxiliary,
        double storageAuxiliary,
        double generationAuxiliary,
        double heatExchangerAuxiliary) =>
        SumNonNegative(distributionAuxiliary, storageAuxiliary, generationAuxiliary, heatExchangerAuxiliary);

    public static double Eq225DhwDistributionPumpAuxiliaryForRecovery(double distributionAuxiliary, double storageAuxiliary) =>
        SumNonNegative(distributionAuxiliary, storageAuxiliary);

    public static double Eq226DhwCirculationPumpAuxiliary(double referenceFloorAreaSquareMetres, double calendarDays)
    {
        RequireNonNegative(referenceFloorAreaSquareMetres, nameof(referenceFloorAreaSquareMetres));
        RequireNonNegative(calendarDays, nameof(calendarDays));
        return EffectiveEpbDistributionPumpEquations.PumpRatedEnergyFromNationalAreaCatalogKwh(
            referenceFloorAreaSquareMetres, 27.0, 0.011, 1.0, 24.0 * calendarDays);
    }

    public static double Eq227DhwStorageChargingPumpAuxiliary(double referenceFloorAreaSquareMetres, double dailyRuntimeHours, double usageDays)
    {
        RequireNonNegative(referenceFloorAreaSquareMetres, nameof(referenceFloorAreaSquareMetres));
        RequireNonNegative(dailyRuntimeHours, nameof(dailyRuntimeHours));
        RequireNonNegative(usageDays, nameof(usageDays));
        return EffectiveEpbDistributionPumpEquations.PumpRatedEnergyFromNationalAreaCatalogKwh(
            referenceFloorAreaSquareMetres, 44.0, 0.076, 1.0, dailyRuntimeHours * usageDays);
    }

    public static double Eq228Or230DhwDailyChargingRuntime(double usefulDhwKilowattHours, double usageDays, double nominalDhwPowerKilowatts)
    {
        RequireNonNegative(usefulDhwKilowattHours, nameof(usefulDhwKilowattHours));
        RequireNonNegative(usageDays, nameof(usageDays));
        RequireNonNegative(nominalDhwPowerKilowatts, nameof(nominalDhwPowerKilowatts));
        if (usefulDhwKilowattHours == 0.0 || usageDays == 0.0) return 0.0;
        if (nominalDhwPowerKilowatts == 0.0)
            throw new InvalidOperationException("H 5056-1 Eq. (228)/(230) requires a positive DHW charging/heat-exchanger power when useful DHW demand is positive.");
        return 2.5 * usefulDhwKilowattHours / (usageDays * nominalDhwPowerKilowatts);
    }

    public static double Eq229DhwHeatExchangerPumpAuxiliary(double referenceFloorAreaSquareMetres, double dailyRuntimeHours, double usageDays)
    {
        RequireNonNegative(referenceFloorAreaSquareMetres, nameof(referenceFloorAreaSquareMetres));
        RequireNonNegative(dailyRuntimeHours, nameof(dailyRuntimeHours));
        RequireNonNegative(usageDays, nameof(usageDays));
        return EffectiveEpbDistributionPumpEquations.PumpRatedEnergyFromNationalAreaCatalogKwh(
            referenceFloorAreaSquareMetres, 44.0, 0.076, 5.0, dailyRuntimeHours * usageDays);
    }

    public static double Eq231DhwGenerationAuxiliary(double boilerAuxiliary, double oilPreheatingAuxiliary, double biomassFeedAuxiliary) =>
        SumNonNegative(boilerAuxiliary, oilPreheatingAuxiliary, biomassFeedAuxiliary);

    public static double Eq232Or233DhwBoilerAuxiliary(double componentPowerKilowatts, double boilerRuntimeHours, bool modulating)
    {
        RequireNonNegative(componentPowerKilowatts, nameof(componentPowerKilowatts));
        RequireNonNegative(boilerRuntimeHours, nameof(boilerRuntimeHours));
        return componentPowerKilowatts * (modulating ? 1.5 : 1.0) * boilerRuntimeHours;
    }

    public static double Table55DhwOilPumpPowerKilowatts(double nominalDhwPowerKilowatts, bool from2004)
    {
        RequireNonNegative(nominalDhwPowerKilowatts, nameof(nominalDhwPowerKilowatts));
        return (from2004 ? 0.01 : 0.02) * nominalDhwPowerKilowatts;
    }

    public static double Table55DhwBurnerFanPowerKilowatts(double nominalDhwPowerKilowatts, bool from2004, bool solidFuel, bool hasFan)
    {
        RequireNonNegative(nominalDhwPowerKilowatts, nameof(nominalDhwPowerKilowatts));
        if (!hasFan) return 0.0;
        var factor = solidFuel ? (from2004 ? 0.0015 : 0.0030) : (from2004 ? 0.0025 : 0.0050);
        return factor * nominalDhwPowerKilowatts;
    }

    public static double Eq234DhwOilPreheatingAuxiliary(double usefulDhw) => 0.005 * Math.Max(0.0, usefulDhw);

    public static double Eq235DhwBiomassScrewAuxiliary(double nominalStorageChargingPowerKilowatts, double modulationFactor, double boilerRuntimeHours) =>
        0.50 * Math.Max(0.0, nominalStorageChargingPowerKilowatts) * Math.Max(0.0, modulationFactor) * Math.Max(0.0, boilerRuntimeHours);

    public static double Eq236DhwBiomassBlowerAuxiliary(double biomassAuxiliaryPowerKilowatts, double usageDays) =>
        0.12 * Math.Max(0.0, biomassAuxiliaryPowerKilowatts) * 0.004 * Math.Max(0.0, usageDays) * 24.0;

    public static double Eq251HeatingOilPreheatingAuxiliary(double heatTransferLosses, double utilizationFactor, double heatGainsAndRecoverableDhw, double usefulDhw, bool combined, double heatingPeriodFraction = 1.0)
    {
        RequireFraction(utilizationFactor, nameof(utilizationFactor));
        RequireFraction(heatingPeriodFraction, nameof(heatingPeriodFraction));
        var baseHeat = heatTransferLosses * heatingPeriodFraction - utilizationFactor * heatingPeriodFraction * heatGainsAndRecoverableDhw;
        if (combined) baseHeat += usefulDhw;
        return 0.005 * Math.Max(0.0, baseHeat);
    }

    public static double Eq252HeatingBiomassScrewAuxiliary(double biomassAuxiliaryPowerKilowatts, double boilerRuntimeHours) =>
        Math.Max(0.0, biomassAuxiliaryPowerKilowatts) * Math.Max(0.0, boilerRuntimeHours);

    public static double Eq253HeatingBiomassBlowerAuxiliary(double biomassAuxiliaryPowerKilowatts, double heatingDays, double usageDays, bool combined)
    {
        var days = combined ? Math.Max(heatingDays, usageDays) : heatingDays;
        return Math.Max(0.0, biomassAuxiliaryPowerKilowatts) * 0.004 * Math.Max(0.0, days) * 24.0;
    }

    public static double Eq239HeatingAuxiliaryEnergy(
        double emissionAuxiliary,
        double distributionAuxiliary,
        double storageAuxiliary,
        double generationAuxiliary) =>
        SumNonNegative(emissionAuxiliary, distributionAuxiliary, storageAuxiliary, generationAuxiliary);

    public static double Eq240HeatingDistributionPumpAuxiliaryForRecovery(double distributionAuxiliary, double storageAuxiliary) =>
        SumNonNegative(distributionAuxiliary, storageAuxiliary);

    public static double Eq241FanCoilAuxiliary(double usefulHeatingDemand) => 0.02 * Math.Max(0.0, usefulHeatingDemand);

    public static double Eq242HeatingDistributionAuxiliary(double hydronicDistributionAuxiliary, double airDistributionAuxiliary) =>
        SumNonNegative(hydronicDistributionAuxiliary, airDistributionAuxiliary);

    public static double Eq243HydronicHeatingPumpAuxiliary(double pumpPowerKilowatts, double heatingRuntimeHours)
    {
        RequireNonNegative(pumpPowerKilowatts, nameof(pumpPowerKilowatts));
        RequireNonNegative(heatingRuntimeHours, nameof(heatingRuntimeHours));
        return EffectiveEpbDistributionPumpEquations.PumpRatedEnergyKwh(pumpPowerKilowatts, heatingRuntimeHours);
    }

    public static double Table56HydronicPumpPowerKilowatts(
        double referenceFloorAreaSquareMetres,
        double designFlowTemperatureCelsius,
        double designReturnTemperatureCelsius,
        bool surfaceHeating) => Table56HydronicPumpPowerKilowatts(referenceFloorAreaSquareMetres,
            designFlowTemperatureCelsius, designReturnTemperatureCelsius,
            surfaceHeating ? H5056EmitterType.SurfaceHeating : H5056EmitterType.RadiatorOrIndividualHeater, null);

    /// <summary>Table 56: fan coils depend on nominal heating power; other emitters depend on area and design temperatures.</summary>
    public static double Table56HydronicPumpPowerKilowatts(
        double referenceFloorAreaSquareMetres,
        double designFlowTemperatureCelsius,
        double designReturnTemperatureCelsius,
        H5056EmitterType emitterType,
        double? nominalHeatingPowerPerSystemKilowatts)
    {
        RequireNonNegative(referenceFloorAreaSquareMetres, nameof(referenceFloorAreaSquareMetres));
        if (!double.IsFinite(designFlowTemperatureCelsius) || !double.IsFinite(designReturnTemperatureCelsius))
            throw new ArgumentOutOfRangeException(nameof(designFlowTemperatureCelsius));
        if (emitterType == H5056EmitterType.FanCoil)
        {
            if (nominalHeatingPowerPerSystemKilowatts is not { } rating || !double.IsFinite(rating) || rating <= 0.0)
                throw new InvalidOperationException("H 5056-1 Table 56 requires positive nominal heating power for a fan-coil hydronic circuit.");
            return 0.01 * rating;
        }
        if (emitterType != H5056EmitterType.RadiatorOrIndividualHeater && emitterType != H5056EmitterType.SurfaceHeating)
            throw new InvalidOperationException("H 5056-1 Table 56 requires an applicable hydronic emitter category.");
        if (emitterType == H5056EmitterType.SurfaceHeating)
            return 0.001 * (80.0 + 0.195 * referenceFloorAreaSquareMetres);
        if (NearlyPair(designFlowTemperatureCelsius, designReturnTemperatureCelsius, 90.0, 70.0))
            return 0.001 * (41.0 + 0.059 * referenceFloorAreaSquareMetres);
        if (NearlyPair(designFlowTemperatureCelsius, designReturnTemperatureCelsius, 70.0, 55.0))
            return 0.001 * (44.0 + 0.076 * referenceFloorAreaSquareMetres);
        return 0.001 * (45.0 + 0.110 * referenceFloorAreaSquareMetres);
    }

    public static double Eq244AirHeatingDistributionAuxiliary(double heatingFanFinalEnergy) => Math.Max(0.0, heatingFanFinalEnergy);

    public static double Eq245HeatingStoragePumpAuxiliary(double referenceFloorAreaSquareMetres, double runtimeHours)
    {
        RequireNonNegative(referenceFloorAreaSquareMetres, nameof(referenceFloorAreaSquareMetres));
        RequireNonNegative(runtimeHours, nameof(runtimeHours));
        return EffectiveEpbDistributionPumpEquations.PumpRatedEnergyFromNationalAreaCatalogKwh(
            referenceFloorAreaSquareMetres, 44.0, 0.076, 1.0, runtimeHours);
    }

    public static double Eq246HeatingStorageRuntime(double requiredHeatingEnergy, double nominalPowerKilowatts)
    {
        RequireNonNegative(requiredHeatingEnergy, nameof(requiredHeatingEnergy));
        RequireNonNegative(nominalPowerKilowatts, nameof(nominalPowerKilowatts));
        if (requiredHeatingEnergy == 0.0) return 0.0;
        if (nominalPowerKilowatts == 0.0)
            throw new InvalidOperationException("H 5056-1 Eq. (246) requires positive nominal power when required heating energy is positive.");
        return requiredHeatingEnergy / nominalPowerKilowatts;
    }

    public static double Eq247HeatingGenerationAuxiliary(double boilerAuxiliary, double oilPreheatingAuxiliary, double biomassFeedAuxiliary) =>
        SumNonNegative(boilerAuxiliary, oilPreheatingAuxiliary, biomassFeedAuxiliary);

    public static double Eq248Or249HeatingBoilerAuxiliary(double componentPowerKilowatts, double heatingRuntimeHours, bool modulating)
    {
        RequireNonNegative(componentPowerKilowatts, nameof(componentPowerKilowatts));
        RequireNonNegative(heatingRuntimeHours, nameof(heatingRuntimeHours));
        return componentPowerKilowatts * (modulating ? 1.5 : 1.0) * heatingRuntimeHours;
    }

    public static double Eq250HeatingBoilerComponentPower(double oilPumpPowerKilowatts, double burnerFanPowerKilowatts) =>
        SumNonNegative(oilPumpPowerKilowatts, burnerFanPowerKilowatts);

    public static double Table57HeatingOilPumpPowerKilowatts(double nominalHeatingPowerKilowatts, bool from2004)
    {
        RequireNonNegative(nominalHeatingPowerKilowatts, nameof(nominalHeatingPowerKilowatts));
        return (from2004 ? 0.01 : 0.02) * nominalHeatingPowerKilowatts;
    }

    public static double Table57HeatingBurnerFanPowerKilowatts(double nominalHeatingPowerKilowatts, bool from2004, bool solidFuel, bool hasFan)
    {
        RequireNonNegative(nominalHeatingPowerKilowatts, nameof(nominalHeatingPowerKilowatts));
        if (!hasFan) return 0.0;
        var factor = solidFuel ? (from2004 ? 0.0015 : 0.0030) : (from2004 ? 0.0025 : 0.0050);
        return factor * nominalHeatingPowerKilowatts;
    }

    public static double Table57BiomassFeedPowerKilowatts(double nominalHeatingPowerKilowatts, bool from2004, bool screw)
    {
        RequireNonNegative(nominalHeatingPowerKilowatts, nameof(nominalHeatingPowerKilowatts));
        var factor = screw ? (from2004 ? 0.02 : 0.04) : (from2004 ? 0.06 : 0.12);
        return factor * nominalHeatingPowerKilowatts;
    }

    public static double Eq256HeatPumpAuxiliary(double auxiliaryDrivePowerKilowatts, double heatPumpRuntimeHours)
    {
        RequireNonNegative(auxiliaryDrivePowerKilowatts, nameof(auxiliaryDrivePowerKilowatts));
        RequireNonNegative(heatPumpRuntimeHours, nameof(heatPumpRuntimeHours));
        return auxiliaryDrivePowerKilowatts * heatPumpRuntimeHours;
    }

    public static double Table58HeatPumpAuxiliaryPowerKilowatts(double heatPumpElectricalRatedPowerKilowatts, bool highEfficiency, bool groundwater)
    {
        RequireNonNegative(heatPumpElectricalRatedPowerKilowatts, nameof(heatPumpElectricalRatedPowerKilowatts));
        var factor = groundwater ? (highEfficiency ? 0.13 : 0.18) : (highEfficiency ? 0.12 : 0.15);
        return factor * heatPumpElectricalRatedPowerKilowatts;
    }

    public static double Eq257SolarAuxiliaryEnergy(
        double controlPowerWatts,
        double usageDays,
        double collectorPumpPowerWatts,
        double collectorPumpAnnualRuntimeHours,
        double valvePowerWatts,
        double valveAnnualRuntimeHours,
        double monthlyIrradiation,
        double annualIrradiation)
    {
        RequireNonNegative(controlPowerWatts, nameof(controlPowerWatts));
        RequireNonNegative(usageDays, nameof(usageDays));
        RequireNonNegative(collectorPumpPowerWatts, nameof(collectorPumpPowerWatts));
        RequireNonNegative(collectorPumpAnnualRuntimeHours, nameof(collectorPumpAnnualRuntimeHours));
        RequireNonNegative(valvePowerWatts, nameof(valvePowerWatts));
        RequireNonNegative(valveAnnualRuntimeHours, nameof(valveAnnualRuntimeHours));
        RequireNonNegative(monthlyIrradiation, nameof(monthlyIrradiation));
        RequireNonNegative(annualIrradiation, nameof(annualIrradiation));
        var irradiationShare = annualIrradiation <= 0.0 ? 0.0 : monthlyIrradiation / annualIrradiation;
        return (controlPowerWatts * usageDays * 24.0
                + (collectorPumpPowerWatts * collectorPumpAnnualRuntimeHours + valvePowerWatts * valveAnnualRuntimeHours) * irradiationShare) / 1000.0;
    }

    public static double Table59SolarCollectorPumpPowerWatts(double apertureAreaSquareMetres) =>
        30.0 + 6.0 * Math.Max(0.0, apertureAreaSquareMetres);

    public static (double PumpRuntimeHours, double ValveRuntimeHours) Table60SolarAnnualRuntimes(bool partialSolarSpaceHeating) =>
        partialSolarSpaceHeating ? (1500.0, 7500.0) : (1000.0, 4500.0);

    public static (double SpecificPumpPowerWattsPerCubicMetrePerHour, double MoistureFactor) Table61HumidifierDefaults(
        H5056HumidifierType humidifierType,
        H5056HumidifierControl control,
        bool moistureIncreaseEightGramsPerKilogram)
    {
        return (humidifierType, control, moistureIncreaseEightGramsPerKilogram) switch
        {
            (H5056HumidifierType.ContactOrTrickle, H5056HumidifierControl.UncontrolledOrValveControlled, false) => (0.01, 1.00),
            (H5056HumidifierType.ContactOrTrickle, H5056HumidifierControl.UncontrolledOrValveControlled, true) => (0.01, 1.00),
            (H5056HumidifierType.RecirculatingSpray, H5056HumidifierControl.Uncontrolled, false) => (0.20, 1.00),
            (H5056HumidifierType.RecirculatingSpray, H5056HumidifierControl.Uncontrolled, true) => (0.20, 1.00),
            (H5056HumidifierType.RecirculatingSpray, H5056HumidifierControl.ValveControlled, false) => (0.20, 1.00),
            (H5056HumidifierType.RecirculatingSpray, H5056HumidifierControl.ValveControlled, true) => (0.20, 1.00),
            (H5056HumidifierType.RecirculatingSpray, H5056HumidifierControl.Cycled, false) => (0.20, 0.35),
            (H5056HumidifierType.RecirculatingSpray, H5056HumidifierControl.Cycled, true) => (0.20, 0.50),
            (H5056HumidifierType.RecirculatingSpray, H5056HumidifierControl.SpeedControlled, false) => (0.20, 0.20),
            (H5056HumidifierType.RecirculatingSpray, H5056HumidifierControl.SpeedControlled, true) => (0.20, 0.30),
            (H5056HumidifierType.HighPressure, H5056HumidifierControl.SpeedControlled, false) => (0.04, 0.35),
            (H5056HumidifierType.HighPressure, H5056HumidifierControl.SpeedControlled, true) => (0.04, 0.50),
            _ => throw new InvalidOperationException($"Table 61 does not define {humidifierType}/{control}.")
        };
    }

    public static double Eq258HumidificationPumpAuxiliary(
        double effectiveAirVolumeCubicMetres,
        double outdoorAirChangeRatePerHour,
        double specificPumpPowerWattsPerCubicMetrePerHour,
        double dailyRltRuntimeHours,
        double usageDays,
        double moistureFactor)
    {
        RequireNonNegative(effectiveAirVolumeCubicMetres, nameof(effectiveAirVolumeCubicMetres));
        RequireNonNegative(outdoorAirChangeRatePerHour, nameof(outdoorAirChangeRatePerHour));
        RequireNonNegative(specificPumpPowerWattsPerCubicMetrePerHour, nameof(specificPumpPowerWattsPerCubicMetrePerHour));
        RequireNonNegative(dailyRltRuntimeHours, nameof(dailyRltRuntimeHours));
        RequireNonNegative(usageDays, nameof(usageDays));
        RequireNonNegative(moistureFactor, nameof(moistureFactor));
        return effectiveAirVolumeCubicMetres * outdoorAirChangeRatePerHour * specificPumpPowerWattsPerCubicMetrePerHour
               * dailyRltRuntimeHours * usageDays * moistureFactor / 1000.0;
    }

    private static bool NearlyPair(double a, double b, double expectedA, double expectedB, double tolerance = 1e-9) =>
        Math.Abs(a - expectedA) <= tolerance && Math.Abs(b - expectedB) <= tolerance;

    /// <summary>H 5056-1 §9 Carnot-quality method for heat-pump COP.</summary>
    public static double HeatPumpCoefficientOfPerformance(
        double thermodynamicQualityFactor,
        double sinkTemperatureCelsius,
        double sourceTemperatureCelsius)
    {
        RequirePositive(thermodynamicQualityFactor, nameof(thermodynamicQualityFactor));
        if (thermodynamicQualityFactor > 1.0)
            throw new ArgumentOutOfRangeException(nameof(thermodynamicQualityFactor), "Thermodynamic quality factor must not exceed one.");
        if (!double.IsFinite(sinkTemperatureCelsius) || !double.IsFinite(sourceTemperatureCelsius))
            throw new ArgumentOutOfRangeException(nameof(sinkTemperatureCelsius));
        var sinkKelvin = sinkTemperatureCelsius + 273.15;
        var lift = sinkTemperatureCelsius - sourceTemperatureCelsius;
        if (sinkKelvin <= 0.0 || lift <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(sinkTemperatureCelsius), "Heat-pump sink temperature must exceed source temperature.");
        return thermodynamicQualityFactor * sinkKelvin / lift;
    }

    public static (double DriveEnergy, double EnvironmentalYield) HeatPumpEnergySplit(double deliveredHeatKilowattHours, double coefficientOfPerformance)
    {
        RequireNonNegative(deliveredHeatKilowattHours, nameof(deliveredHeatKilowattHours));
        RequirePositive(coefficientOfPerformance, nameof(coefficientOfPerformance));
        var drive = deliveredHeatKilowattHours / coefficientOfPerformance;
        return (drive, Math.Max(0.0, deliveredHeatKilowattHours - drive));
    }

    /// <summary>Table-58-style circulation auxiliary derived from heat-pump electrical rated power.</summary>
    public static double HeatPumpSourcePumpAuxiliaryPowerKilowatts(double heatPumpThermalPowerKilowatts, double coefficientOfPerformance, bool highEfficiency, bool groundwater)
    {
        RequireNonNegative(heatPumpThermalPowerKilowatts, nameof(heatPumpThermalPowerKilowatts));
        RequirePositive(coefficientOfPerformance, nameof(coefficientOfPerformance));
        var electrical = heatPumpThermalPowerKilowatts / coefficientOfPerformance;
        var factor = groundwater ? (highEfficiency ? 0.13 : 0.18) : (highEfficiency ? 0.12 : 0.15);
        return factor * electrical;
    }

    /// <summary>H 5056-1 Eq. (72): storage operating-temperature difference.</summary>
    public static double Eq72HeatingStorageTemperatureDifference(double meanStorageTemperatureCelsius, double roomTemperatureCelsius)
    {
        RequireFinite(meanStorageTemperatureCelsius, nameof(meanStorageTemperatureCelsius));
        RequireFinite(roomTemperatureCelsius, nameof(roomTemperatureCelsius));
        var delta = meanStorageTemperatureCelsius - roomTemperatureCelsius;
        if (delta < 0.0) throw new ArgumentOutOfRangeException(nameof(meanStorageTemperatureCelsius), "Storage operating temperature must not be below its room temperature for Eq. (72).");
        return delta;
    }

    /// <summary>H 5056-1 Eq. (71): monthly room-heating storage loss including connection losses.</summary>
    public static double Eq71MonthlyHeatingStorageLoss(double testLossKilowattHoursPerDay, double connectionLossWattsPerKelvin, double storageTemperatureDifferenceKelvin, double heatingDays, double referenceTemperatureDifferenceKelvin = 45.0)
    {
        RequireNonNegative(testLossKilowattHoursPerDay, nameof(testLossKilowattHoursPerDay));
        RequireNonNegative(connectionLossWattsPerKelvin, nameof(connectionLossWattsPerKelvin));
        RequireNonNegative(storageTemperatureDifferenceKelvin, nameof(storageTemperatureDifferenceKelvin));
        RequireNonNegative(heatingDays, nameof(heatingDays));
        RequirePositive(referenceTemperatureDifferenceKelvin, nameof(referenceTemperatureDifferenceKelvin));
        return StorageStandingLoss(testLossKilowattHoursPerDay,connectionLossWattsPerKelvin,
            storageTemperatureDifferenceKelvin,heatingDays,referenceTemperatureDifferenceKelvin);
    }

    // Common physical conductance/loss equation for DHW Eq.35 and heating Eq.71.
    // The public wrappers retain the different service calendars and temperature-domain checks.
    private static double StorageStandingLoss(double testLoss,double connections,double delta,double days,double referenceDelta)
        =>(testLoss/(24.0*referenceDelta)+connections/1000.0)*delta*days*24.0;

    /// <summary>Compatibility wrapper for older non-typed storage routes; Eq. (71) with no connection term.</summary>
    public static double HeatingStorageLoss(double testLossKilowattHoursPerDay, double meanStorageTemperatureCelsius, double roomTemperatureCelsius, double heatingDays, double referenceTemperatureDifferenceKelvin = 45.0) =>
        Eq71MonthlyHeatingStorageLoss(testLossKilowattHoursPerDay, 0.0, Eq72HeatingStorageTemperatureDifference(meanStorageTemperatureCelsius, roomTemperatureCelsius), heatingDays, referenceTemperatureDifferenceKelvin);

    /// <summary>Solar collector monthly gross heat from irradiance and the standard quadratic efficiency form.</summary>
    public static double SolarCollectorGrossYield(
        double collectorAreaSquareMetres,
        double monthlyIrradiationKilowattHoursPerSquareMetre,
        double opticalEfficiency,
        double linearLossCoefficientWattsPerSquareMetreKelvin,
        double meanCollectorTemperatureCelsius,
        double meanOutdoorTemperatureCelsius,
        double equivalentSunHours = 100.0)
    {
        RequireNonNegative(collectorAreaSquareMetres, nameof(collectorAreaSquareMetres));
        RequireNonNegative(monthlyIrradiationKilowattHoursPerSquareMetre, nameof(monthlyIrradiationKilowattHoursPerSquareMetre));
        RequireFraction(opticalEfficiency, nameof(opticalEfficiency));
        RequireNonNegative(linearLossCoefficientWattsPerSquareMetreKelvin, nameof(linearLossCoefficientWattsPerSquareMetreKelvin));
        RequirePositive(equivalentSunHours, nameof(equivalentSunHours));
        return global::IVANCALC.Epb.Core.TechnicalSystems.En15316Part43UnifiedRenewablePhysics.H5056EngineeringCollectorGrossKWh(
            collectorAreaSquareMetres, monthlyIrradiationKilowattHoursPerSquareMetre, opticalEfficiency,
            linearLossCoefficientWattsPerSquareMetreKelvin, meanCollectorTemperatureCelsius,
            meanOutdoorTemperatureCelsius, equivalentSunHours);
    }

    /// <summary>Gross PV yield before self-use/export allocation.</summary>
    public static double PhotovoltaicGrossYield(double peakPowerKilowatts, double irradiationKilowattHoursPerSquareMetre, double referenceIrradianceKilowattsPerSquareMetre, double performanceRatio) =>
        global::IVANCALC.Epb.Core.TechnicalSystems.En15316Part43UnifiedRenewablePhysics.PvGrossElectricityKWh(
            irradiationKilowattHoursPerSquareMetre, peakPowerKilowatts, performanceRatio,
            referenceIrradianceKilowattsPerSquareMetre);

    /// <summary>Monthly battery-assisted PV self-use, bounded by demand, yield, capacity and round-trip efficiency.</summary>
    public static (double DirectUse, double StorageUse, double Export) AllocatePvWithStorage(
        double demandKilowattHours,
        double grossPvKilowattHours,
        double storageCapacityKilowattHours,
        double roundTripEfficiency)
    {
        RequireNonNegative(demandKilowattHours, nameof(demandKilowattHours));
        RequireNonNegative(grossPvKilowattHours, nameof(grossPvKilowattHours));
        RequireNonNegative(storageCapacityKilowattHours, nameof(storageCapacityKilowattHours));
        RequireFraction(roundTripEfficiency, nameof(roundTripEfficiency));
        var direct = Math.Min(demandKilowattHours, grossPvKilowattHours);
        var excess = Math.Max(0.0, grossPvKilowattHours - direct);
        var deficit = Math.Max(0.0, demandKilowattHours - direct);
        var charged = Math.Min(storageCapacityKilowattHours, excess);
        var storageUse = Math.Min(deficit, charged * roundTripEfficiency);
        var export = Math.Max(0.0, excess - charged);
        return (direct, storageUse, export);
    }

    /// <summary>H 5056-1 §15 CHP/fuel-cell balance from useful thermal output and efficiencies.</summary>
    public static (double FuelInput, double ElectricalYield, double ThermalLoss) ChpEnergyBalance(
        double deliveredHeatKilowattHours,
        double thermalEfficiency,
        double electricalEfficiency)
    {
        RequireNonNegative(deliveredHeatKilowattHours, nameof(deliveredHeatKilowattHours));
        RequirePositive(thermalEfficiency, nameof(thermalEfficiency));
        RequireNonNegative(electricalEfficiency, nameof(electricalEfficiency));
        if (thermalEfficiency + electricalEfficiency > 1.0 + 1e-12)
            throw new ArgumentOutOfRangeException(nameof(electricalEfficiency), "CHP thermal + electrical efficiency cannot exceed one.");
        var input = deliveredHeatKilowattHours / thermalEfficiency;
        var electricity = input * electricalEfficiency;
        return (input, electricity, Math.Max(0.0, input - deliveredHeatKilowattHours - electricity));
    }

    /// <summary>
    /// H 5056-1 Eq. (259): steam-humidification final energy equals useful steam demand multiplied
    /// by the end-energy factor fSt,EE from Table 62. The factor is not a thermodynamic efficiency.
    /// </summary>
    public static double SteamHumidificationFinalEnergy(double usefulHumidificationKilowattHours, double endEnergyFactor)
    {
        RequireNonNegative(usefulHumidificationKilowattHours, nameof(usefulHumidificationKilowattHours));
        RequirePositive(endEnergyFactor, nameof(endEnergyFactor));
        return usefulHumidificationKilowattHours * endEnergyFactor;
    }


    /// <summary>H 5056-1 Eq. (178): useful air-heating demand Qlh equals QH,RLT,SO.</summary>
    public static double Eq178UsefulAirHeating(double qHrltSoKilowattHours)
    {
        RequireNonNegative(qHrltSoKilowattHours, nameof(qHrltSoKilowattHours));
        return qHrltSoKilowattHours;
    }

    /// <summary>H 5056-1 Eq. (179): total air-heating losses including Qcorr,h.</summary>
    public static double Eq179AirHeatingLoss(double emissionLoss, double distributionLoss, double transferLoss, double airHeatingCorrection)
    {
        RequireNonNegative(emissionLoss, nameof(emissionLoss));
        RequireNonNegative(distributionLoss, nameof(distributionLoss));
        RequireNonNegative(transferLoss, nameof(transferLoss));
        RequireNonNegative(airHeatingCorrection, nameof(airHeatingCorrection));
        return emissionLoss + distributionLoss + transferLoss + airHeatingCorrection;
    }

    /// <summary>H 5056-1 Eq. (180): air-heating emission loss.</summary>
    public static double Eq180AirHeatingEmissionLoss(double usefulAirHeating, double emissionEfficiency)
    {
        RequireNonNegative(usefulAirHeating, nameof(usefulAirHeating));
        RequireFraction(emissionEfficiency, nameof(emissionEfficiency));
        return (1.0 - emissionEfficiency) * usefulAirHeating;
    }

    /// <summary>H 5056-1 Eq. (181): air distribution inside the conditioned zone.</summary>
    public static double Eq181AirDistributionLossInsideConditionedZone() => 0.0;

    /// <summary>H 5056-1 Eq. (182): exact external-duct surface loss, qLH,Ll default 16 W/m².</summary>
    public static double Eq182AirDistributionLossOutsideConditionedZone(double specificLossWattsPerSquareMetre, double ductSurfaceSquareMetres, double dailyRltHours, double usageDays)
    {
        RequireNonNegative(specificLossWattsPerSquareMetre, nameof(specificLossWattsPerSquareMetre));
        RequireNonNegative(ductSurfaceSquareMetres, nameof(ductSurfaceSquareMetres));
        RequireNonNegative(dailyRltHours, nameof(dailyRltHours));
        RequireNonNegative(usageDays, nameof(usageDays));
        return specificLossWattsPerSquareMetre * ductSurfaceSquareMetres * dailyRltHours * usageDays / 1000.0;
    }

    /// <summary>H 5056-1 Eq. (183): default air-distribution loss factor.</summary>
    public static double Eq183AirDistributionLossDefault(double usefulAirHeating, double lossFactor)
    {
        RequireNonNegative(usefulAirHeating, nameof(usefulAirHeating));
        RequireFraction(lossFactor, nameof(lossFactor));
        return lossFactor * usefulAirHeating;
    }

    /// <summary>H 5056-1 Eq. (184): air-heating transfer loss.</summary>
    public static double Eq184AirHeatingTransferLoss(double usefulAirHeating, double transferEfficiency)
    {
        RequireNonNegative(usefulAirHeating, nameof(usefulAirHeating));
        RequireFraction(transferEfficiency, nameof(transferEfficiency));
        return (1.0 - transferEfficiency) * usefulAirHeating;
    }

    /// <summary>H 5056-1 Eq. (185): direct air-heating supply is the sum of direct stages.</summary>
    public static double Eq185DirectAirHeatingSupply(params double[] directStages)
    {
        ArgumentNullException.ThrowIfNull(directStages);
        return SumNonNegative(directStages);
    }

    /// <summary>H 5056-1 Eq. (187), transcribed literally. Allocation policy is handled outside the kernel.</summary>
    public static double Eq187DirectSecondStageSupply(double directShare, double usefulAirHeating, double totalAirHeatingLoss, double airHeatingCorrection, double frostPreheaterSupply)
    {
        RequireFraction(directShare, nameof(directShare));
        RequireNonNegative(usefulAirHeating, nameof(usefulAirHeating));
        RequireNonNegative(totalAirHeatingLoss, nameof(totalAirHeatingLoss));
        RequireNonNegative(airHeatingCorrection, nameof(airHeatingCorrection));
        RequireNonNegative(frostPreheaterSupply, nameof(frostPreheaterSupply));
        return directShare * (usefulAirHeating + totalAirHeatingLoss + airHeatingCorrection) - frostPreheaterSupply;
    }

    /// <summary>H 5056-1 Eq. (188), transcribed literally without a hidden non-negative clamp.</summary>
    public static double Eq188IndirectAirHeatingSupply(double usefulAirHeating, double totalAirHeatingLoss, double airHeatingCorrection, double directAirHeatingSupply)
    {
        RequireNonNegative(usefulAirHeating, nameof(usefulAirHeating));
        RequireNonNegative(totalAirHeatingLoss, nameof(totalAirHeatingLoss));
        RequireNonNegative(airHeatingCorrection, nameof(airHeatingCorrection));
        RequireNonNegative(directAirHeatingSupply, nameof(directAirHeatingSupply));
        return usefulAirHeating + totalAirHeatingLoss - airHeatingCorrection - directAirHeatingSupply;
    }

    /// <summary>H 5056-1 Eq. (189): combined prepared heat.</summary>
    public static double Eq189CombinedAirHeatingSupply(double indirectSupply, double directSupply)
    {
        RequireFinite(indirectSupply, nameof(indirectSupply));
        RequireFinite(directSupply, nameof(directSupply));
        return indirectSupply + directSupply;
    }

    /// <summary>H 5056-1 Eq. (190)/(191): minimum frost-protection supply-air temperature.</summary>
    public static double Eq190To191FrostMinimumSupplyTemperature(double frostSpreadingKelvin, double recoveryEfficiencyOrFraction)
    {
        RequirePositive(frostSpreadingKelvin, nameof(frostSpreadingKelvin));
        RequireFraction(recoveryEfficiencyOrFraction, nameof(recoveryEfficiencyOrFraction));
        return -1.5 - frostSpreadingKelvin * (1.0 - recoveryEfficiencyOrFraction);
    }

    /// <summary>H 5056-1 Eq. (193): electrical frost-preheater power.</summary>
    public static double Eq193FrostPreheaterPowerKilowatts(double specificPowerWattsPerCubicMetrePerHour, double airLeakageEfficiency, double volumeFlowCubicMetresPerHour)
    {
        RequireNonNegative(specificPowerWattsPerCubicMetrePerHour, nameof(specificPowerWattsPerCubicMetrePerHour));
        RequireFraction(airLeakageEfficiency, nameof(airLeakageEfficiency));
        RequireNonNegative(volumeFlowCubicMetresPerHour, nameof(volumeFlowCubicMetresPerHour));
        return specificPowerWattsPerCubicMetrePerHour * airLeakageEfficiency * volumeFlowCubicMetresPerHour / 1000.0;
    }

    /// <summary>H 5056-1 Eq. (194): specific frost-preheater power, using rho*c = 0.34 Wh/(m³K).</summary>
    public static double Eq194SpecificFrostPreheaterPower(double minimumSupplyTemperatureCelsius, double designOutdoorTemperatureCelsius, double volumetricHeatCapacityWhPerCubicMetreKelvin = 0.34)
    {
        RequirePositive(volumetricHeatCapacityWhPerCubicMetreKelvin, nameof(volumetricHeatCapacityWhPerCubicMetreKelvin));
        RequireFinite(minimumSupplyTemperatureCelsius, nameof(minimumSupplyTemperatureCelsius));
        RequireFinite(designOutdoorTemperatureCelsius, nameof(designOutdoorTemperatureCelsius));
        return volumetricHeatCapacityWhPerCubicMetreKelvin * Math.Max(0.0, minimumSupplyTemperatureCelsius - designOutdoorTemperatureCelsius);
    }

    /// <summary>H 5056-1 Eq. (195): design outdoor temperature before heat recovery.</summary>
    public static double Eq195FrostDesignOutdoorTemperatureBeforeRecovery(double designOutdoorTemperatureCelsius, double groundTemperatureCorrectionKelvin = 5.0)
    {
        RequireFinite(designOutdoorTemperatureCelsius, nameof(designOutdoorTemperatureCelsius));
        RequireNonNegative(groundTemperatureCorrectionKelvin, nameof(groundTemperatureCorrectionKelvin));
        return designOutdoorTemperatureCelsius - groundTemperatureCorrectionKelvin;
    }

    /// <summary>H 5056-1 Eq. (192): uncontrolled frost-preheater monthly energy.</summary>
    public static double Eq192UncontrolledFrostPreheaterEnergy(double electricalPowerKilowatts, double runtimeHours)
    {
        RequireNonNegative(electricalPowerKilowatts, nameof(electricalPowerKilowatts));
        RequireNonNegative(runtimeHours, nameof(runtimeHours));
        return electricalPowerKilowatts * runtimeHours;
    }

    /// <summary>H 5056-1 Eq. (196): controlled frost-preheater energy for explicit temperature-duration intervals.</summary>
    public static double Eq196ControlledFrostPreheaterEnergy(double electricalPowerKilowatts, double minimumSupplyTemperatureCelsius, double designOutdoorTemperatureBeforeRecoveryCelsius, IEnumerable<(double OutdoorTemperatureCelsius, double DurationHours)> intervals)
    {
        RequireNonNegative(electricalPowerKilowatts, nameof(electricalPowerKilowatts));
        ArgumentNullException.ThrowIfNull(intervals);
        var denominator = minimumSupplyTemperatureCelsius - designOutdoorTemperatureBeforeRecoveryCelsius;
        if (!double.IsFinite(denominator) || denominator <= 0.0)
            throw new InvalidOperationException("EAW-H5056-AIR-030: Eq.(196) requires a positive frost-control temperature denominator.");
        var energy = 0.0;
        foreach (var interval in intervals)
        {
            RequireFinite(interval.OutdoorTemperatureCelsius, nameof(intervals));
            RequireNonNegative(interval.DurationHours, nameof(intervals));
            energy += electricalPowerKilowatts
                      * (minimumSupplyTemperatureCelsius - interval.OutdoorTemperatureCelsius) / denominator
                      * interval.DurationHours;
        }
        return energy;
    }

    /// <summary>H 5056-1 Eq. (258): evaporative humidifier pump energy.</summary>
    public static double Eq258EvaporativeHumidifierPumpEnergy(double effectiveAirVolumeCubicMetres, double operatingAirChangePerHour, double electricalSpecificPowerWattsPerCubicMetrePerHour, double dailyRltHours, double usageDays, double humidificationFactor)
    {
        RequireNonNegative(effectiveAirVolumeCubicMetres, nameof(effectiveAirVolumeCubicMetres));
        RequireNonNegative(operatingAirChangePerHour, nameof(operatingAirChangePerHour));
        RequireNonNegative(electricalSpecificPowerWattsPerCubicMetrePerHour, nameof(electricalSpecificPowerWattsPerCubicMetrePerHour));
        RequireNonNegative(dailyRltHours, nameof(dailyRltHours));
        RequireNonNegative(usageDays, nameof(usageDays));
        RequireNonNegative(humidificationFactor, nameof(humidificationFactor));
        return effectiveAirVolumeCubicMetres * operatingAirChangePerHour * electricalSpecificPowerWattsPerCubicMetrePerHour
               * dailyRltHours * usageDays * humidificationFactor / 1000.0;
    }

    /// <summary>H 5056-1 §14 evaporative humidification: final energy equals pump auxiliary energy.</summary>
    public static double EvaporativeHumidificationFinalEnergy(double pumpAuxiliaryKilowattHours)
    {
        RequireNonNegative(pumpAuxiliaryKilowattHours, nameof(pumpAuxiliaryKilowattHours));
        return pumpAuxiliaryKilowattHours;
    }

    public static double Eq317AnnualUsefulDhw(IEnumerable<double> monthlyUsefulDhw) => SumFinite(monthlyUsefulDhw, nameof(monthlyUsefulDhw));

    public static double Eq318SpecificAnnualUsefulDhw(double annualUsefulDhw, double grossFloorAreaSquareMetres)
    {
        RequirePositive(grossFloorAreaSquareMetres, nameof(grossFloorAreaSquareMetres));
        return annualUsefulDhw / grossFloorAreaSquareMetres;
    }

    public static double Eq319SpecificAnnualHeatingEnergyDemand(double annualHeatingEnergyDemand, double grossFloorAreaSquareMetres)
    {
        RequirePositive(grossFloorAreaSquareMetres, nameof(grossFloorAreaSquareMetres));
        return annualHeatingEnergyDemand / grossFloorAreaSquareMetres;
    }

    public static double Eq320MonthlyHeatingTechnologyEnergyDemand(double heatingEnergyDemand, double usefulSpaceHeating, double usefulDhw, double environmentalYieldHeating, double environmentalYieldDhw, double netSolarYield) =>
        heatingEnergyDemand - usefulSpaceHeating - usefulDhw + environmentalYieldHeating + environmentalYieldDhw + netSolarYield;

    public static double Eq321MonthlyReferenceHeatingTechnologyEnergyDemand(double referenceHeatingEnergyDemand, double usefulSpaceHeating, double usefulDhw) =>
        referenceHeatingEnergyDemand - usefulSpaceHeating - usefulDhw;

    public static double Eq322SpecificAnnualHeatingTechnologyEnergyDemand(IEnumerable<double> monthlyHeatingTechnologyEnergyDemand, double grossFloorAreaSquareMetres)
    {
        RequirePositive(grossFloorAreaSquareMetres, nameof(grossFloorAreaSquareMetres));
        return SumFinite(monthlyHeatingTechnologyEnergyDemand, nameof(monthlyHeatingTechnologyEnergyDemand)) / grossFloorAreaSquareMetres;
    }

    public static double Eq323SpecificAnnualSpaceHeatingTechnologyEnergyDemand(double annualHeatingEnergyDemandForSpaceHeating, double annualUsefulSpaceHeating, double grossFloorAreaSquareMetres)
    {
        RequirePositive(grossFloorAreaSquareMetres, nameof(grossFloorAreaSquareMetres));
        return (annualHeatingEnergyDemandForSpaceHeating - annualUsefulSpaceHeating) / grossFloorAreaSquareMetres;
    }

    public static double Eq324SpecificAnnualDhwTechnologyEnergyDemand(double annualHeatingEnergyDemandForDhw, double annualUsefulDhw, double grossFloorAreaSquareMetres)
    {
        RequirePositive(grossFloorAreaSquareMetres, nameof(grossFloorAreaSquareMetres));
        return (annualHeatingEnergyDemandForDhw - annualUsefulDhw) / grossFloorAreaSquareMetres;
    }

    public static MonthlyValues<EnergyKWh> Vector(Func<int, double> function) =>
        new(Enumerable.Range(0, 12).Select(function));

    private static double SumFinite(IEnumerable<double> values, string name)
    {
        ArgumentNullException.ThrowIfNull(values);
        var result = 0.0;
        foreach (var value in values)
        {
            if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(name, "All values must be finite.");
            result += value;
        }
        return result;
    }

    private static double SumNonNegative(params double[] values)
    {
        foreach (var value in values) RequireNonNegative(value, nameof(values));
        return values.Sum();
    }

    private static double ValidatedPipeProduct(double lengthMetres, double heatEmissionWattsPerMetreKelvin, double correction)
    {
        RequireNonNegative(lengthMetres, nameof(lengthMetres));
        RequireNonNegative(heatEmissionWattsPerMetreKelvin, nameof(heatEmissionWattsPerMetreKelvin));
        RequireNonNegative(correction, nameof(correction));
        return lengthMetres * heatEmissionWattsPerMetreKelvin * correction;
    }

    private static void ValidatePipeTerm(double temperatureDifferenceKelvin, string name) =>
        RequireNonNegative(temperatureDifferenceKelvin, name);

    private static void RequireFinite(double value, string name)
    {
        if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(name, value, "Value must be finite.");
    }

    private static void RequirePositive(double value, string name)
    {
        if (!double.IsFinite(value) || value <= 0.0) throw new ArgumentOutOfRangeException(name, value, "Value must be finite and > 0.");
    }

    private static void RequireNonNegative(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0.0) throw new ArgumentOutOfRangeException(name, value, "Value must be finite and >= 0.");
    }

    private static void RequireFraction(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0.0 || value > 1.0) throw new ArgumentOutOfRangeException(name, value, "Value must be in [0, 1].");
    }
}
