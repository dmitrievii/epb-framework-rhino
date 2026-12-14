using IVANCALC.Eaw.Core.TechnicalSystems;

namespace IVANCALC.Eaw.Normative.At2025.H5058_1;

/// <summary>H 5058-1 cooling loss/final-energy identities used by the integrated branch.</summary>
public static class H5058EquationKernel
{
    public static double Eq1CorrectedCoolingDemand(double coolingDemand, double regulationFactor)
    {
        RequireNonNegative(coolingDemand, nameof(coolingDemand)); RequirePositive(regulationFactor, nameof(regulationFactor));
        return coolingDemand * regulationFactor;
    }

    public static double Eq2To3StaticCoolingShare(double correctedCoolingDemand, double rltRoomCooling, double coolingDays, bool staticSystemPresent)
    {
        RequireNonNegative(correctedCoolingDemand, nameof(correctedCoolingDemand));
        RequireNonNegative(rltRoomCooling, nameof(rltRoomCooling));
        RequireNonNegative(coolingDays, nameof(coolingDays));
        if (!staticSystemPresent || coolingDays <= 1e-12) return 0.0;
        return Math.Max(0.0, correctedCoolingDemand - rltRoomCooling);
    }

    public static double Eq4CoolingDays(double calendarDays, double coolingPeriodFraction) => CoolingDays(calendarDays, coolingPeriodFraction);

    public static double Eq9To10RltRoomCooling(double rltCoolingAtSite, double coolingDays)
    {
        RequireNonNegative(rltCoolingAtSite, nameof(rltCoolingAtSite)); RequireNonNegative(coolingDays, nameof(coolingDays));
        return coolingDays <= 1e-12 ? 0.0 : rltCoolingAtSite;
    }

    public static double Eq11RltTotalUsefulCooling(double rltRoomCooling, double airEmissionLoss, double airDistributionLoss)
    {
        RequireNonNegative(rltRoomCooling, nameof(rltRoomCooling)); RequireNonNegative(airEmissionLoss, nameof(airEmissionLoss)); RequireNonNegative(airDistributionLoss, nameof(airDistributionLoss));
        return rltRoomCooling + airEmissionLoss + airDistributionLoss;
    }

    /// <summary>
    /// Solves the implicit Eq. (11)/(12) pair with QA,RLT,l = 0 and QV,RLT,l = fK * QC,RLT,ges.
    /// </summary>
    public static double Eq11To12RltTotalUsefulCooling(double rltRoomCooling, double airDistributionLossFactor)
    {
        RequireNonNegative(rltRoomCooling, nameof(rltRoomCooling)); RequireFractionBelowOne(airDistributionLossFactor, nameof(airDistributionLossFactor));
        return rltRoomCooling / (1.0 - airDistributionLossFactor);
    }

    public static double Eq12AirDistributionLoss(double rltTotalUsefulCooling, double lossFactor)
    {
        RequireNonNegative(rltTotalUsefulCooling, nameof(rltTotalUsefulCooling)); RequireFraction(lossFactor, nameof(lossFactor));
        return rltTotalUsefulCooling * lossFactor;
    }

    public static double Eq13RltGeneratorUsefulCooling(double rltTotalUsefulCooling, double emissionLoss, double distributionLoss, double storageLoss)
    {
        RequireNonNegative(rltTotalUsefulCooling, nameof(rltTotalUsefulCooling)); RequireNonNegative(emissionLoss, nameof(emissionLoss)); RequireNonNegative(distributionLoss, nameof(distributionLoss)); RequireNonNegative(storageLoss, nameof(storageLoss));
        return EffectiveEpbThermalEquations.CoolingGeneratorRequirementKwh(
            rltTotalUsefulCooling,emissionLoss,distributionLoss,storageLoss);
    }

    public static double Eq14RltEmissionLoss(double rltTotalUsefulCooling, double emissionEfficiency, double sensibleEfficiency)
    {
        RequireNonNegative(rltTotalUsefulCooling, nameof(rltTotalUsefulCooling)); RequireEfficiency(emissionEfficiency, nameof(emissionEfficiency)); RequireEfficiency(sensibleEfficiency, nameof(sensibleEfficiency));
        return ((1.0 - emissionEfficiency) + (1.0 - sensibleEfficiency)) * rltTotalUsefulCooling;
    }

    public static double Eq15RltDistributionLoss(double rltTotalUsefulCooling, double distributionEfficiency)
    {
        RequireNonNegative(rltTotalUsefulCooling, nameof(rltTotalUsefulCooling)); RequireEfficiency(distributionEfficiency, nameof(distributionEfficiency));
        return EffectiveEpbThermalEquations.CoolingDistributionLossKwh(
            rltTotalUsefulCooling,distributionEfficiency);
    }

    public static double Eq16StaticGeneratorUsefulCooling(double staticUsefulCooling, double emissionLoss, double distributionLoss, double storageLoss)
    {
        RequireNonNegative(staticUsefulCooling, nameof(staticUsefulCooling)); RequireNonNegative(emissionLoss, nameof(emissionLoss)); RequireNonNegative(distributionLoss, nameof(distributionLoss)); RequireNonNegative(storageLoss, nameof(storageLoss));
        return EffectiveEpbThermalEquations.CoolingGeneratorRequirementKwh(
            staticUsefulCooling,emissionLoss,distributionLoss,storageLoss);
    }

    public static double Eq17StaticEmissionLoss(double staticUsefulCooling, double emissionEfficiency, double sensibleEfficiency)
    {
        RequireNonNegative(staticUsefulCooling, nameof(staticUsefulCooling)); RequireEfficiency(emissionEfficiency, nameof(emissionEfficiency)); RequireEfficiency(sensibleEfficiency, nameof(sensibleEfficiency));
        return ((1.0 - emissionEfficiency) + (1.0 - sensibleEfficiency)) * staticUsefulCooling;
    }

    public static double Eq18StaticDistributionLoss(double staticUsefulCooling, double distributionEfficiency)
    {
        RequireNonNegative(staticUsefulCooling, nameof(staticUsefulCooling)); RequireEfficiency(distributionEfficiency, nameof(distributionEfficiency));
        return EffectiveEpbThermalEquations.CoolingDistributionLossKwh(
            staticUsefulCooling,distributionEfficiency);
    }

    /// <summary>H 5058-1:2025-10 Eq. (19): annual generator-useful cooling over all RLT and static sectors.</summary>
    public static double Eq19AnnualGeneratorUsefulCooling(
        IReadOnlyList<double> monthlyRltGeneratorUsefulCooling,
        IReadOnlyList<double> monthlyStaticGeneratorUsefulCooling)
    {
        ArgumentNullException.ThrowIfNull(monthlyRltGeneratorUsefulCooling);
        ArgumentNullException.ThrowIfNull(monthlyStaticGeneratorUsefulCooling);
        if (monthlyRltGeneratorUsefulCooling.Count != 12 || monthlyStaticGeneratorUsefulCooling.Count != 12)
            throw new ArgumentException("Exactly twelve monthly values are required.");
        var total = 0.0;
        for (var i = 0; i < 12; i++)
        {
            RequireNonNegative(monthlyRltGeneratorUsefulCooling[i], nameof(monthlyRltGeneratorUsefulCooling));
            RequireNonNegative(monthlyStaticGeneratorUsefulCooling[i], nameof(monthlyStaticGeneratorUsefulCooling));
            total += monthlyRltGeneratorUsefulCooling[i] + monthlyStaticGeneratorUsefulCooling[i];
        }
        return total;
    }

    /// <summary>H 5058-1:2025-10 Eq. (20): nominal-capacity allocation among multiple machines.</summary>
    public static double[] Eq20NominalCapacityAllocation(IReadOnlyList<double> nominalCoolingCapacitiesKilowatts)
    {
        ArgumentNullException.ThrowIfNull(nominalCoolingCapacitiesKilowatts);
        if (nominalCoolingCapacitiesKilowatts.Count == 0)
            throw new ArgumentException("At least one cooling machine is required.", nameof(nominalCoolingCapacitiesKilowatts));
        var total = 0.0;
        foreach (var capacity in nominalCoolingCapacitiesKilowatts)
        {
            RequirePositive(capacity, nameof(nominalCoolingCapacitiesKilowatts));
            total += capacity;
        }
        return nominalCoolingCapacitiesKilowatts.Select(x => x / total).ToArray();
    }

    public static double Eq20AllocatedGeneratorUsefulCooling(double annualGeneratorUsefulCooling, double nominalCapacityFraction)
    {
        RequireNonNegative(annualGeneratorUsefulCooling, nameof(annualGeneratorUsefulCooling));
        RequireFraction(nominalCapacityFraction, nameof(nominalCapacityFraction));
        return annualGeneratorUsefulCooling * nominalCapacityFraction;
    }

    public static double Eq21CompressionAnnualFinalEnergy(double annualGeneratorUsefulCooling, double energyEfficiencyRatio, double partLoadFactor)
        => CompressionFinalEnergy(annualGeneratorUsefulCooling, energyEfficiencyRatio, partLoadFactor);

    public static double Eq22NominalEnergyEfficiencyRatio(double nominalCoolingCapacityKilowatts, double nominalElectricalPowerKilowatts)
    {
        RequirePositive(nominalCoolingCapacityKilowatts, nameof(nominalCoolingCapacityKilowatts));
        RequirePositive(nominalElectricalPowerKilowatts, nameof(nominalElectricalPowerKilowatts));
        return nominalCoolingCapacityKilowatts / nominalElectricalPowerKilowatts;
    }

    public static double Eq23AbsorptionAnnualFinalHeat(double annualGeneratorUsefulCooling, double thermalRatio, double partLoadFactor)
        => AbsorptionFinalHeat(annualGeneratorUsefulCooling, thermalRatio, partLoadFactor);

    public static double Eq24NominalAbsorptionThermalRatio(double nominalCoolingCapacityKilowatts, double nominalThermalInputKilowatts)
    {
        RequirePositive(nominalCoolingCapacityKilowatts, nameof(nominalCoolingCapacityKilowatts));
        RequirePositive(nominalThermalInputKilowatts, nameof(nominalThermalInputKilowatts));
        return nominalCoolingCapacityKilowatts / nominalThermalInputKilowatts;
    }

    public static double Eq25DistrictCoolingAnnualFinalEnergy(double annualGeneratorUsefulCooling)
        => DistrictCoolingFinalEnergy(annualGeneratorUsefulCooling, H5058NormativeDefaults.DistrictCoolingSupplyFactor);

    /// <summary>Compatibility helper retained for declared-efficiency assignments outside the audited Eq. (1)-(18) route.</summary>
    public static double DemandAtGenerator(double usefulCooling, double emissionEfficiency, double distributionEfficiency)
    {
        RequireNonNegative(usefulCooling, nameof(usefulCooling)); RequireEfficiency(emissionEfficiency, nameof(emissionEfficiency)); RequireEfficiency(distributionEfficiency, nameof(distributionEfficiency));
        return usefulCooling / (emissionEfficiency * distributionEfficiency);
    }

    public static double CompressionFinalEnergy(double usefulAtGenerator, double energyEfficiencyRatio, double partLoadFactor = 1.0)
    {
        RequireNonNegative(usefulAtGenerator, nameof(usefulAtGenerator)); RequirePositive(energyEfficiencyRatio, nameof(energyEfficiencyRatio)); RequirePositive(partLoadFactor, nameof(partLoadFactor));
        return usefulAtGenerator / (energyEfficiencyRatio * partLoadFactor);
    }

    public static double AbsorptionFinalHeat(double usefulAtGenerator, double thermalCop, double partLoadFactor = 1.0)
    {
        RequireNonNegative(usefulAtGenerator, nameof(usefulAtGenerator)); RequirePositive(thermalCop, nameof(thermalCop)); RequirePositive(partLoadFactor, nameof(partLoadFactor));
        return usefulAtGenerator / (thermalCop * partLoadFactor);
    }

    public static double DistrictCoolingFinalEnergy(double usefulAtGenerator, double supplyFactor)
    {
        RequireNonNegative(usefulAtGenerator, nameof(usefulAtGenerator)); RequirePositive(supplyFactor, nameof(supplyFactor)); return usefulAtGenerator * supplyFactor;
    }

    /// <summary>H 5058-1:2025-10 Eq. (26).</summary>
    public static double Eq26AnnualHeatRejectionElectricity(double nominalHeatRejectionCapacityKilowatts, double specificElectricityRatio, double heatRejectionPartLoadFactor, double annualOperatingHours)
    {
        RequireNonNegative(nominalHeatRejectionCapacityKilowatts, nameof(nominalHeatRejectionCapacityKilowatts));
        RequireNonNegative(specificElectricityRatio, nameof(specificElectricityRatio));
        RequireNonNegative(heatRejectionPartLoadFactor, nameof(heatRejectionPartLoadFactor));
        RequireNonNegative(annualOperatingHours, nameof(annualOperatingHours));
        return nominalHeatRejectionCapacityKilowatts * specificElectricityRatio * heatRejectionPartLoadFactor * annualOperatingHours;
    }

    /// <summary>H 5058-1:2025-10 Eq. (27), silent cooling.</summary>
    public static double Eq27SilentCoolingAnnualHeatRejectionElectricity(double annualGeneratorUsefulCooling, double specificElectricityRatio)
    {
        RequireNonNegative(annualGeneratorUsefulCooling, nameof(annualGeneratorUsefulCooling));
        RequireNonNegative(specificElectricityRatio, nameof(specificElectricityRatio));
        return annualGeneratorUsefulCooling * specificElectricityRatio;
    }

    /// <summary>H 5058-1:2025-10 Eq. (28).</summary>
    public static double Eq28CompressionNominalHeatRejectionCapacity(double nominalCoolingCapacityKilowatts, double energyEfficiencyRatio)
    {
        RequireNonNegative(nominalCoolingCapacityKilowatts, nameof(nominalCoolingCapacityKilowatts));
        RequirePositive(energyEfficiencyRatio, nameof(energyEfficiencyRatio));
        return nominalCoolingCapacityKilowatts * (1.0 + 1.0 / energyEfficiencyRatio);
    }

    /// <summary>H 5058-1:2025-10 Eq. (29).</summary>
    public static double Eq29AbsorptionNominalHeatRejectionCapacity(double nominalCoolingCapacityKilowatts, double nominalThermalRatio)
    {
        RequireNonNegative(nominalCoolingCapacityKilowatts, nameof(nominalCoolingCapacityKilowatts));
        RequirePositive(nominalThermalRatio, nameof(nominalThermalRatio));
        return nominalCoolingCapacityKilowatts * (1.0 + 1.0 / nominalThermalRatio);
    }

    /// <summary>H 5058-1:2025-10 Eq. (30).</summary>
    public static double Eq30AnnualHeatRejectionOperatingHours(IEnumerable<double> monthlyCoolingOperatingHours)
    {
        ArgumentNullException.ThrowIfNull(monthlyCoolingOperatingHours);
        var values = monthlyCoolingOperatingHours.ToArray();
        if (values.Length != 12) throw new ArgumentException("Exactly twelve monthly operating-hour values are required.", nameof(monthlyCoolingOperatingHours));
        foreach (var value in values) RequireNonNegative(value, nameof(monthlyCoolingOperatingHours));
        return values.Sum();
    }

    /// <summary>H 5058-1:2025-10 Table 15, fully automated demand-controlled operation.</summary>
    public static double FullyAutomaticCoolingOperatingHours(double dailyRltHours, double monthlyUsageDays, double coolingPeriodFraction)
    {
        RequireNonNegative(dailyRltHours, nameof(dailyRltHours)); RequireNonNegative(monthlyUsageDays, nameof(monthlyUsageDays)); RequireFraction(coolingPeriodFraction, nameof(coolingPeriodFraction));
        return dailyRltHours * monthlyUsageDays * coolingPeriodFraction;
    }

    /// <summary>H 5058-1:2025-10 Table 15, seasonal night/weekend shutdown.</summary>
    public static double SeasonalNightWeekendCoolingOperatingHours(double calendarDays, double coolingDays, double monthlyUsageDays, double nightSetbackHoursPerDay, double weekendSetbackHoursPerWeek)
    {
        RequirePositive(calendarDays, nameof(calendarDays)); RequireNonNegative(coolingDays, nameof(coolingDays)); RequireNonNegative(monthlyUsageDays, nameof(monthlyUsageDays)); RequireNonNegative(nightSetbackHoursPerDay, nameof(nightSetbackHoursPerDay)); RequireNonNegative(weekendSetbackHoursPerWeek, nameof(weekendSetbackHoursPerWeek));
        var fraction = coolingDays / calendarDays;
        return Math.Min(24.0 * coolingDays, Math.Max(0.0, coolingDays * 24.0 - monthlyUsageDays * fraction * nightSetbackHoursPerDay - coolingDays / 7.0 * weekendSetbackHoursPerWeek));
    }

    public static double SeasonalCoolingOperatingHours(double coolingDays) { RequireNonNegative(coolingDays, nameof(coolingDays)); return 24.0 * coolingDays; }
    public static double YearRoundMonthlyOperatingHours(double calendarDays) { RequirePositive(calendarDays, nameof(calendarDays)); return 24.0 * calendarDays; }

    /// <summary>Reconciled monthly allocation of annual Eq. (26)/(27) energy by monthly generator-useful cooling share.</summary>
    public static double AllocateAnnualEnergyByMonthlyUsefulShare(double annualEnergy, double monthlyGeneratorUsefulCooling, double annualGeneratorUsefulCooling)
    {
        RequireNonNegative(annualEnergy, nameof(annualEnergy)); RequireNonNegative(monthlyGeneratorUsefulCooling, nameof(monthlyGeneratorUsefulCooling)); RequireNonNegative(annualGeneratorUsefulCooling, nameof(annualGeneratorUsefulCooling));
        return annualGeneratorUsefulCooling <= 1e-15 ? 0.0 : annualEnergy * monthlyGeneratorUsefulCooling / annualGeneratorUsefulCooling;
    }

    /// <summary>H 5058-1:2025-10 Eq. (31).</summary>
    public static double Eq31RoomFanElectricity(double roomFanSpecificEnergyRatio, double staticGeneratorUsefulCooling, double dailyRltOperatingHours, double monthlyUsageDays)
    {
        RequireNonNegative(roomFanSpecificEnergyRatio, nameof(roomFanSpecificEnergyRatio)); RequireNonNegative(staticGeneratorUsefulCooling, nameof(staticGeneratorUsefulCooling)); RequireNonNegative(dailyRltOperatingHours, nameof(dailyRltOperatingHours)); RequireNonNegative(monthlyUsageDays, nameof(monthlyUsageDays));
        return roomFanSpecificEnergyRatio * staticGeneratorUsefulCooling * dailyRltOperatingHours / 1000.0 * monthlyUsageDays;
    }


    /// <summary>H 5058-1:2025-10 Eq. (32).</summary>
    public static double Eq32AnnualStaticPumpElectricity(IEnumerable<double> monthlyValues) => SumTwelveNonNegative(monthlyValues, nameof(monthlyValues));
    /// <summary>H 5058-1:2025-10 Eq. (33).</summary>
    public static double Eq33AnnualRltPumpElectricity(IEnumerable<double> monthlyValues) => SumTwelveNonNegative(monthlyValues, nameof(monthlyValues));
    /// <summary>H 5058-1:2025-10 Eq. (34).</summary>
    public static double Eq34StaticPumpElectricity(double hydraulicEnergy, double distributionEffortFactor) => PumpElectricity(hydraulicEnergy, distributionEffortFactor);
    /// <summary>H 5058-1:2025-10 Eq. (35).</summary>
    public static double Eq35RltPumpElectricity(double hydraulicEnergy, double distributionEffortFactor) => PumpElectricity(hydraulicEnergy, distributionEffortFactor);
    /// <summary>H 5058-1:2025-10 Eq. (36).</summary>
    public static double Eq36StaticHydraulicEnergy(double hydraulicPowerKilowatts, double operatingHours, double loadFactor, double balancingFactor) => HydraulicEnergy(hydraulicPowerKilowatts, operatingHours, loadFactor, balancingFactor);
    /// <summary>H 5058-1:2025-10 Eq. (37).</summary>
    public static double Eq37RltHydraulicEnergy(double hydraulicPowerKilowatts, double operatingHours, double loadFactor, double balancingFactor) => HydraulicEnergy(hydraulicPowerKilowatts, operatingHours, loadFactor, balancingFactor);
    /// <summary>H 5058-1:2025-10 Eq. (38). Volume flow is interpreted dimensionally as m³/s.</summary>
    public static double Eq38StaticHydraulicPower(double designPressurePascal, double designVolumeFlowCubicMetresPerSecond) => HydraulicPower(designPressurePascal, designVolumeFlowCubicMetresPerSecond);
    /// <summary>H 5058-1:2025-10 Eq. (39). Volume flow is interpreted dimensionally as m³/s.</summary>
    public static double Eq39RltHydraulicPower(double designPressurePascal, double designVolumeFlowCubicMetresPerSecond) => HydraulicPower(designPressurePascal, designVolumeFlowCubicMetresPerSecond);
    /// <summary>H 5058-1:2025-10 Eq. (40).</summary>
    public static double Eq40StaticDesignPressure(double conditionedFloorAreaSquareMetres, double generatorHeatExchangerDropKilopascal, double controlValveDropKilopascal, double consumerHeatExchangerDropKilopascal)
    { RequireNonNegative(conditionedFloorAreaSquareMetres, nameof(conditionedFloorAreaSquareMetres)); return 120.0 * (15.0 + 0.08 * conditionedFloorAreaSquareMetres) * 1.3 + 1000.0 * SumNonNegative(generatorHeatExchangerDropKilopascal, controlValveDropKilopascal, consumerHeatExchangerDropKilopascal); }
    /// <summary>H 5058-1:2025-10 Eq. (41).</summary>
    public static double Eq41RltDesignPressure(double conditionedFloorAreaSquareMetres, double generatorHeatExchangerDropKilopascal, double controlValveDropKilopascal, double consumerHeatExchangerDropKilopascal)
    { RequireNonNegative(conditionedFloorAreaSquareMetres, nameof(conditionedFloorAreaSquareMetres)); return 120.0 * (20.0 + 0.01 * conditionedFloorAreaSquareMetres) * 1.3 + 1000.0 * SumNonNegative(generatorHeatExchangerDropKilopascal, controlValveDropKilopascal, consumerHeatExchangerDropKilopascal); }
    /// <summary>H 5058-1:2025-10 Eq. (42), a = 0.4.</summary>
    public static double Eq42ContinuousThrottleValvePressureDrop(double consumerHeatExchangerDropKilopascal)
    { RequireNonNegative(consumerHeatExchangerDropKilopascal, nameof(consumerHeatExchangerDropKilopascal)); const double authority = 0.4; return authority / (1.0 - authority) * consumerHeatExchangerDropKilopascal; }
    /// <summary>H 5058-1:2025-10 Eq. (43). The printed symbol-table unit m³/h is dimensionally inconsistent; this API uses m³/s.</summary>
    public static double Eq43StaticDesignVolumeFlow(double designCoolingCapacityKilowatts, double temperatureSpreadKelvin, double specificHeatCapacityKilojoulesPerKilogramKelvin = 4.19, double densityKilogramsPerCubicMetre = 1000.0) => DesignVolumeFlow(designCoolingCapacityKilowatts, temperatureSpreadKelvin, specificHeatCapacityKilojoulesPerKilogramKelvin, densityKilogramsPerCubicMetre);
    /// <summary>H 5058-1:2025-10 Eq. (44). The printed symbol-table unit m³/h is dimensionally inconsistent; this API uses m³/s.</summary>
    public static double Eq44RltDesignVolumeFlow(double designCoolingCapacityKilowatts, double temperatureSpreadKelvin, double specificHeatCapacityKilojoulesPerKilogramKelvin = 4.19, double densityKilogramsPerCubicMetre = 1000.0) => DesignVolumeFlow(designCoolingCapacityKilowatts, temperatureSpreadKelvin, specificHeatCapacityKilojoulesPerKilogramKelvin, densityKilogramsPerCubicMetre);
    public static double Eq45StaticCompressionDesignCapacity(double nominalCoolingCapacityKilowatts, double energyEfficiencyRatio) => Eq28CompressionNominalHeatRejectionCapacity(nominalCoolingCapacityKilowatts, energyEfficiencyRatio);
    public static double Eq46RltCompressionDesignCapacity(double nominalCoolingCapacityKilowatts, double energyEfficiencyRatio) => Eq28CompressionNominalHeatRejectionCapacity(nominalCoolingCapacityKilowatts, energyEfficiencyRatio);
    public static double Eq47StaticAbsorptionDesignCapacity(double nominalCoolingCapacityKilowatts, double nominalThermalRatio) => Eq29AbsorptionNominalHeatRejectionCapacity(nominalCoolingCapacityKilowatts, nominalThermalRatio);
    public static double Eq48RltAbsorptionDesignCapacity(double nominalCoolingCapacityKilowatts, double nominalThermalRatio) => Eq29AbsorptionNominalHeatRejectionCapacity(nominalCoolingCapacityKilowatts, nominalThermalRatio);
    public static double Eq49StaticNominalCapacity(double totalNominalCapacityKilowatts, double annualStaticGeneratorUsefulCooling, double annualTotalGeneratorUsefulCooling) => AllocateNominalCapacity(totalNominalCapacityKilowatts, annualStaticGeneratorUsefulCooling, annualTotalGeneratorUsefulCooling);
    public static double Eq50RltNominalCapacity(double totalNominalCapacityKilowatts, double annualRltGeneratorUsefulCooling, double annualTotalGeneratorUsefulCooling) => AllocateNominalCapacity(totalNominalCapacityKilowatts, annualRltGeneratorUsefulCooling, annualTotalGeneratorUsefulCooling);
    public static double Eq51StaticLoadFactor(double monthlyGeneratorUsefulCooling, double designCoolingCapacityKilowatts, double operatingHours) => LoadFactor(monthlyGeneratorUsefulCooling, designCoolingCapacityKilowatts, operatingHours);
    public static double Eq52RltLoadFactor(double monthlyGeneratorUsefulCooling, double designCoolingCapacityKilowatts, double operatingHours) => LoadFactor(monthlyGeneratorUsefulCooling, designCoolingCapacityKilowatts, operatingHours);
    public static double Eq53StaticOverflowAdjustedLoadFactor(double baseLoadFactor, double minimumVolumeFlow, double designVolumeFlow) => OverflowAdjustedLoadFactor(baseLoadFactor, minimumVolumeFlow, designVolumeFlow);
    public static double Eq54RltOverflowAdjustedLoadFactor(double baseLoadFactor, double minimumVolumeFlow, double designVolumeFlow) => OverflowAdjustedLoadFactor(baseLoadFactor, minimumVolumeFlow, designVolumeFlow);
    public static double Eq55StaticDistributionEffortFactor(double pumpEfficiencyFactor, double controlCoefficient1, double controlCoefficient2, double loadFactor) => DistributionEffortFactor(pumpEfficiencyFactor, controlCoefficient1, controlCoefficient2, loadFactor);
    public static double Eq56RltDistributionEffortFactor(double pumpEfficiencyFactor, double controlCoefficient1, double controlCoefficient2, double loadFactor) => DistributionEffortFactor(pumpEfficiencyFactor, controlCoefficient1, controlCoefficient2, loadFactor);
    public static double Eq57StaticPumpEfficiencyFactor(double nominalElectricalPowerKilowatts, double hydraulicPowerKilowatts) => KnownPumpEfficiencyFactor(nominalElectricalPowerKilowatts, hydraulicPowerKilowatts);
    public static double Eq58RltPumpEfficiencyFactor(double nominalElectricalPowerKilowatts, double hydraulicPowerKilowatts) => KnownPumpEfficiencyFactor(nominalElectricalPowerKilowatts, hydraulicPowerKilowatts);
    public static double Eq59StaticDefaultPumpEfficiencyFactor(double hydraulicPowerKilowatts, double adaptationFactor, double buildingFactor) => DefaultPumpEfficiencyFactor(hydraulicPowerKilowatts, adaptationFactor, buildingFactor);
    public static double Eq60RltDefaultPumpEfficiencyFactor(double hydraulicPowerKilowatts, double adaptationFactor, double buildingFactor) => DefaultPumpEfficiencyFactor(hydraulicPowerKilowatts, adaptationFactor, buildingFactor);
    private static double SumTwelveNonNegative(IEnumerable<double> values, string parameterName) { ArgumentNullException.ThrowIfNull(values); var a = values.ToArray(); if (a.Length != 12) throw new ArgumentException("Exactly twelve monthly values are required.", parameterName); foreach (var x in a) RequireNonNegative(x, parameterName); return a.Sum(); }
    private static double PumpElectricity(double hydraulicEnergy, double effortFactor) { return EffectiveEpbDistributionPumpEquations.PumpElectricityKwh(hydraulicEnergy,effortFactor); }
    private static double HydraulicEnergy(double hydraulicPower, double hours, double load, double balancing) { return EffectiveEpbDistributionPumpEquations.HydraulicEnergyKwh(hydraulicPower,hours,load,balancing); }
    private static double HydraulicPower(double pressure, double flow) { return EffectiveEpbDistributionPumpEquations.HydraulicPowerKwFromPaM3s(pressure,flow); }
    private static double SumNonNegative(params double[] values) { foreach (var x in values) RequireNonNegative(x, nameof(values)); return values.Sum(); }
    private static double DesignVolumeFlow(double capacity, double spread, double cp, double density) { return EffectiveEpbDistributionPumpEquations.DesignVolumeFlowM3s(capacity,spread,cp,density); }
    private static double AllocateNominalCapacity(double total, double branchAnnual, double totalAnnual) { RequireNonNegative(total, nameof(total)); RequireNonNegative(branchAnnual, nameof(branchAnnual)); RequireNonNegative(totalAnnual, nameof(totalAnnual)); return totalAnnual <= 1e-15 ? 0.0 : total * branchAnnual / totalAnnual; }
    private static double LoadFactor(double monthly, double capacity, double hours) { RequireNonNegative(monthly, nameof(monthly)); RequireNonNegative(capacity, nameof(capacity)); RequireNonNegative(hours, nameof(hours)); return monthly <= 1e-15 || capacity <= 1e-15 || hours <= 1e-15 ? 0.0 : monthly / (capacity * hours); }
    private static double OverflowAdjustedLoadFactor(double betaPrime, double minimumFlow, double designFlow) { RequireNonNegative(betaPrime, nameof(betaPrime)); RequireNonNegative(minimumFlow, nameof(minimumFlow)); RequirePositive(designFlow, nameof(designFlow)); return betaPrime + (1.0 - betaPrime) * minimumFlow / designFlow; }
    private static double DistributionEffortFactor(double efficiency, double cp1, double cp2, double beta) { return EffectiveEpbDistributionPumpEquations.AustrianPumpEffortFactor(efficiency,cp1,cp2,beta); }
    private static double KnownPumpEfficiencyFactor(double nominalElectricalPower, double hydraulicPower) { return EffectiveEpbDistributionPumpEquations.PumpKnownEfficiencyFactor(nominalElectricalPower,hydraulicPower); }
    private static double DefaultPumpEfficiencyFactor(double hydraulicPower, double adaptation, double building) { return EffectiveEpbDistributionPumpEquations.AustrianDefaultPumpEfficiencyFactor(hydraulicPower,adaptation,building); }

    public static double PumpEnergyFromRatio(double suppliedCooling, double energyRatio)
    {
        RequireNonNegative(suppliedCooling, nameof(suppliedCooling)); RequireNonNegative(energyRatio, nameof(energyRatio)); return suppliedCooling * energyRatio;
    }

    /// <summary>H 5058-1:2025-10 section 5.5.3 cooling-period fraction from monthly cooling gain/loss ratios.</summary>
    public static double[] CoolingPeriodFractions(IReadOnlyList<double> gammaCooling, IReadOnlyList<double> coolingNumericalParameter)
    {
        ArgumentNullException.ThrowIfNull(gammaCooling); ArgumentNullException.ThrowIfNull(coolingNumericalParameter);
        if (gammaCooling.Count != 12 || coolingNumericalParameter.Count != 12) throw new ArgumentException("Exactly twelve monthly values are required.");
        var inv = new double[12];
        for (var i = 0; i < 12; i++)
        {
            var g = gammaCooling[i];
            if (double.IsNaN(g) || double.IsNegativeInfinity(g)) throw new ArgumentOutOfRangeException(nameof(gammaCooling));
            inv[i] = g == 0.0 ? double.PositiveInfinity : 1.0 / g;
        }
        return CoolingPeriodFractionsFromInverseGamma(inv, coolingNumericalParameter);
    }

    /// <summary>Eq. (8) plus Eq. (5)-(7), evaluated without materializing non-finite gamma values in public contracts.</summary>
    public static double[] CoolingPeriodFractionsFromEq8Inputs(
        IReadOnlyList<double> modifiedCoolingGains,
        IReadOnlyList<double> coolingLosses,
        IReadOnlyList<double> coolingNumericalParameter)
    {
        ArgumentNullException.ThrowIfNull(modifiedCoolingGains); ArgumentNullException.ThrowIfNull(coolingLosses); ArgumentNullException.ThrowIfNull(coolingNumericalParameter);
        if (modifiedCoolingGains.Count != 12 || coolingLosses.Count != 12 || coolingNumericalParameter.Count != 12)
            throw new ArgumentException("Exactly twelve monthly values are required.");
        var inverseGamma = new double[12];
        for (var i = 0; i < 12; i++)
        {
            var gains = modifiedCoolingGains[i]; var losses = coolingLosses[i];
            RequireNonNegative(gains, nameof(modifiedCoolingGains));
            if (!double.IsFinite(losses)) throw new ArgumentOutOfRangeException(nameof(coolingLosses));
            // H 5058-1:2025-10 §5.5.4 Eq.(8), retain signed Q_l. A negative
            // inverse gamma must reach the calendar substitution in §5.5.3.
            inverseGamma[i] = gains <= 1e-15 ? (losses < 0 ? double.NegativeInfinity : double.PositiveInfinity) : losses / gains;
        }
        return CoolingPeriodFractionsFromInverseGamma(inverseGamma, coolingNumericalParameter);
    }

    public static double[] CoolingPeriodFractionsFromInverseGamma(IReadOnlyList<double> inverseGammaCooling, IReadOnlyList<double> coolingNumericalParameter)
    {
        ArgumentNullException.ThrowIfNull(inverseGammaCooling); ArgumentNullException.ThrowIfNull(coolingNumericalParameter);
        if (inverseGammaCooling.Count != 12 || coolingNumericalParameter.Count != 12) throw new ArgumentException("Exactly twelve monthly values are required.");
        var inv = inverseGammaCooling.ToArray();
        if (inv.Any(double.IsNaN)) throw new ArgumentOutOfRangeException(nameof(inverseGammaCooling));
        for (var i = 0; i < 12; i++) if (inv[i] < 0.0) inv[i] = NextPositiveCyclic(inverseGammaCooling, i);
        var result = new double[12];
        for (var i = 0; i < 12; i++)
        {
            var a = coolingNumericalParameter[i]; RequirePositive(a, nameof(coolingNumericalParameter));
            // Eq.(5) defines gamma_lim=(a+1)/a; Eq.(6)/(7) compare reciprocal values.
            var limit = a / (a + 1.0);
            var current = inv[i];
            var start = MeanAllowInfinity(inv[(i + 11) % 12], current);
            var end = MeanAllowInfinity(current, inv[(i + 1) % 12]);
            var lower = Math.Min(start, end); var upper = Math.Max(start, end);
            if (upper < limit) { result[i] = 1.0; continue; }
            if (lower > limit) { result[i] = 0.0; continue; }
            double fraction;
            if (current > limit)
                fraction = 0.5 * SafeRatio(limit - lower, current - lower);
            else
                fraction = 0.5 + 0.5 * SafeRatio(limit - current, upper - current);
            result[i] = Math.Clamp(fraction, 0.0, 1.0);
        }
        return result;
    }

    public static double CoolingDays(double calendarDays, double coolingPeriodFraction)
    {
        RequirePositive(calendarDays, nameof(calendarDays)); RequireFraction(coolingPeriodFraction, nameof(coolingPeriodFraction));
        return calendarDays * coolingPeriodFraction;
    }

    private static double NextPositiveCyclic(IReadOnlyList<double> values, int index)
    {
        for (var distance = 1; distance < 12; distance++)
        {
            // Forward month order, with Dec -> Jan wrap; original vector only.
            var after = values[(index + distance) % 12]; if (after > 0.0) return after;
        }
        throw new ArgumentException("H 5058 cooling-period calculation requires at least one positive 1/gamma_C month.", nameof(values));
    }

    private static double MeanAllowInfinity(double a, double b) => double.IsPositiveInfinity(a) || double.IsPositiveInfinity(b) ? double.PositiveInfinity : (a + b) / 2.0;

    private static double SafeRatio(double numerator, double denominator)
    {
        if (double.IsPositiveInfinity(denominator)) return double.IsPositiveInfinity(numerator) ? 1.0 : 0.0;
        if (Math.Abs(denominator) <= 1e-15) return numerator <= 0.0 ? 0.0 : 1.0;
        return numerator / denominator;
    }


    /// <summary>Monthly decomposition used to sum the monthly intermediate results entering annual Eq. (61).</summary>
    public static double Eq61MonthlyCoolingEnergyDemand(
        double compressionMachineElectricity,
        double absorptionMachineHeat,
        double heatRejectionElectricity,
        double rltPumpElectricity,
        double staticPumpElectricity,
        double roomFanElectricity,
        double airTransportCoolingElectricity,
        double districtCoolingEnergy)
        => SumCoolingEnergy(compressionMachineElectricity, absorptionMachineHeat, heatRejectionElectricity,
            rltPumpElectricity, staticPumpElectricity, roomFanElectricity, airTransportCoolingElectricity, districtCoolingEnergy);

    /// <summary>H 5058-1:2025-10 Eq. (61).</summary>
    public static double Eq61AnnualCoolingEnergyDemand(
        double annualCompressionMachineElectricity,
        double annualAbsorptionMachineHeat,
        double annualHeatRejectionElectricity,
        double annualRltPumpElectricity,
        double annualStaticPumpElectricity,
        double annualRoomFanElectricity,
        double annualAirTransportCoolingElectricity,
        double annualDistrictCoolingEnergy)
        => SumCoolingEnergy(annualCompressionMachineElectricity, annualAbsorptionMachineHeat, annualHeatRejectionElectricity,
            annualRltPumpElectricity, annualStaticPumpElectricity, annualRoomFanElectricity, annualAirTransportCoolingElectricity, annualDistrictCoolingEnergy);

    /// <summary>H 5058-1:2025-10 Eq. (62).</summary>
    public static double Eq62SpecificAnnualCoolingEnergyDemand(double annualCoolingEnergyDemandKilowattHours, double conditionedGrossFloorAreaSquareMetres)
    {
        RequireNonNegative(annualCoolingEnergyDemandKilowattHours, nameof(annualCoolingEnergyDemandKilowattHours));
        RequirePositive(conditionedGrossFloorAreaSquareMetres, nameof(conditionedGrossFloorAreaSquareMetres));
        return annualCoolingEnergyDemandKilowattHours / conditionedGrossFloorAreaSquareMetres;
    }

    /// <summary>H 5058-1:2025-10 Eq. (63).</summary>
    public static double Eq63AnnualCoolingTechnologyEnergyDemand(double annualCoolingEnergyDemandKilowattHours)
    {
        RequireNonNegative(annualCoolingEnergyDemandKilowattHours, nameof(annualCoolingEnergyDemandKilowattHours));
        return annualCoolingEnergyDemandKilowattHours;
    }

    /// <summary>H 5058-1:2025-10 Eq. (64).</summary>
    public static double Eq64SpecificAnnualCoolingTechnologyEnergyDemand(double annualCoolingTechnologyEnergyDemandKilowattHours, double conditionedGrossFloorAreaSquareMetres)
    {
        RequireNonNegative(annualCoolingTechnologyEnergyDemandKilowattHours, nameof(annualCoolingTechnologyEnergyDemandKilowattHours));
        RequirePositive(conditionedGrossFloorAreaSquareMetres, nameof(conditionedGrossFloorAreaSquareMetres));
        return annualCoolingTechnologyEnergyDemandKilowattHours / conditionedGrossFloorAreaSquareMetres;
    }

    public static double SumCoolingEnergy(params double[] components)
    {
        ArgumentNullException.ThrowIfNull(components); if (components.Any(x => !double.IsFinite(x) || x < 0.0)) throw new ArgumentOutOfRangeException(nameof(components)); return components.Sum();
    }

    private static void RequireNonNegative(double v, string n) { if (!double.IsFinite(v) || v < 0.0) throw new ArgumentOutOfRangeException(n); }
    private static void RequirePositive(double v, string n) { if (!double.IsFinite(v) || v <= 0.0) throw new ArgumentOutOfRangeException(n); }
    private static void RequireFraction(double v, string n) { if (!double.IsFinite(v) || v < 0.0 || v > 1.0) throw new ArgumentOutOfRangeException(n); }
    private static void RequireFractionBelowOne(double v, string n) { if (!double.IsFinite(v) || v < 0.0 || v >= 1.0) throw new ArgumentOutOfRangeException(n); }
    private static void RequireEfficiency(double v, string n) { if (!double.IsFinite(v) || v <= 0.0 || v > 1.0) throw new ArgumentOutOfRangeException(n); }
}
