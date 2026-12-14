namespace IVANCALC.Eaw.Normative.At2025.H5057_1;

/// <summary>Independently testable H 5057-1 equation kernel. Validation-result data are not referenced.</summary>
public static class H5057EquationKernel
{
    /// <summary>H 5057-1 equation (1): RLT heating-period days equal H 5056 heating days dHeiz.</summary>
    public static double Eq1RltHeatingDays(double heatingDays, double calendarDays)
    {
        RequireNonNegative(heatingDays, nameof(heatingDays)); RequirePositive(calendarDays, nameof(calendarDays));
        if (heatingDays > calendarDays + 1e-9) throw new ArgumentOutOfRangeException(nameof(heatingDays));
        return Math.Clamp(heatingDays, 0.0, calendarDays);
    }

    /// <summary>H 5057-1 equation (2): RLT cooling-period days are the complement of dHeiz.</summary>
    public static double Eq2RltCoolingDays(double heatingDays, double calendarDays) =>
        calendarDays - Eq1RltHeatingDays(heatingDays, calendarDays);

    /// <summary>H 5057-1 equation (3): usage days belonging to the RLT heating period.</summary>
    public static double Eq3UsageDaysHeating(double usageDays, double heatingDays, double calendarDays)
    {
        RequireNonNegative(usageDays, nameof(usageDays)); RequirePositive(calendarDays, nameof(calendarDays));
        if (usageDays > calendarDays + 1e-9) throw new ArgumentOutOfRangeException(nameof(usageDays));
        return usageDays * Eq1RltHeatingDays(heatingDays, calendarDays) / calendarDays;
    }

    /// <summary>H 5057-1 equation (4): usage days belonging to the RLT cooling period.</summary>
    public static double Eq4UsageDaysCooling(double usageDays, double heatingDays, double calendarDays)
    {
        RequireNonNegative(usageDays, nameof(usageDays)); RequirePositive(calendarDays, nameof(calendarDays));
        if (usageDays > calendarDays + 1e-9) throw new ArgumentOutOfRangeException(nameof(usageDays));
        return usageDays * Eq2RltCoolingDays(heatingDays, calendarDays) / calendarDays;
    }

    public static double Eq10AirRenewalMonthlyAirChange(double fullLoadAirChangePerHour, double dailyUsageHours, double usageDays, double calendarDays)
    {
        RequireNonNegative(fullLoadAirChangePerHour, nameof(fullLoadAirChangePerHour));
        RequireNonNegative(dailyUsageHours, nameof(dailyUsageHours)); RequireNonNegative(usageDays, nameof(usageDays)); RequirePositive(calendarDays, nameof(calendarDays));
        return fullLoadAirChangePerHour * dailyUsageHours * usageDays / (24.0 * calendarDays);
    }

    public static double Eq11NightMonthlyAirChange(double nightAirChangePerHour, double dailyNightHours, double usageDays, double calendarDays)
    {
        RequireNonNegative(nightAirChangePerHour, nameof(nightAirChangePerHour)); RequireNonNegative(dailyNightHours, nameof(dailyNightHours));
        RequireNonNegative(usageDays, nameof(usageDays)); RequirePositive(calendarDays, nameof(calendarDays));
        return nightAirChangePerHour * dailyNightHours * usageDays / (24.0 * calendarDays);
    }

    /// <summary>Equations (36)/(37), fan electrical power [kW], SFP [W/(m3/s)], flow [m3/h].</summary>
    public static double Eq36To37FanPowerKilowatts(double maximumVolumeFlowCubicMetresPerHour, double specificFanPowerWattsPerCubicMetrePerSecond)
    {
        RequireNonNegative(maximumVolumeFlowCubicMetresPerHour, nameof(maximumVolumeFlowCubicMetresPerHour));
        RequireNonNegative(specificFanPowerWattsPerCubicMetrePerSecond, nameof(specificFanPowerWattsPerCubicMetrePerSecond));
        return maximumVolumeFlowCubicMetresPerHour * specificFanPowerWattsPerCubicMetrePerSecond / (3600.0 * 1000.0);
    }

    /// <summary>Equations (42)/(43): SFP = pressure difference / total fan efficiency.</summary>
    public static double Eq42To43SpecificFanPower(double pressureDifferencePascal, double totalEfficiency)
    {
        RequireNonNegative(pressureDifferencePascal, nameof(pressureDifferencePascal)); RequireEfficiency(totalEfficiency, nameof(totalEfficiency));
        return pressureDifferencePascal / totalEfficiency;
    }

    public static double FanPowerFromPressureKilowatts(double volumeFlowCubicMetresPerHour, double pressureRisePascal, double totalEfficiency) =>
        Eq36To37FanPowerKilowatts(volumeFlowCubicMetresPerHour, Eq42To43SpecificFanPower(pressureRisePascal, totalEfficiency));

    /// <summary>H 5057 VVS pressure law for a constant and a variable network resistance fraction.</summary>
    public static double VariableFanPowerFraction(double volumeFraction, double constantPressureFraction)
    {
        var x = Math.Clamp(volumeFraction, 0.0, 1.0); var fp = Math.Clamp(constantPressureFraction, 0.0, 1.0);
        return x * (fp + (1.0 - fp) * x * x);
    }

    /// <summary>Integral approximation used by the default VVS branch: sum(v^3) = sum(V)*(0.8*vMean+0.2*vMax)^2.</summary>
    public static double VvsCubicFlowMoment(double integratedVolumeCubicMetres, double meanVolumeFlowCubicMetresPerHour, double maximumVolumeFlowCubicMetresPerHour)
    {
        RequireNonNegative(integratedVolumeCubicMetres, nameof(integratedVolumeCubicMetres)); RequireNonNegative(meanVolumeFlowCubicMetresPerHour, nameof(meanVolumeFlowCubicMetresPerHour));
        RequireNonNegative(maximumVolumeFlowCubicMetresPerHour, nameof(maximumVolumeFlowCubicMetresPerHour));
        var v = 0.8 * meanVolumeFlowCubicMetresPerHour + 0.2 * maximumVolumeFlowCubicMetresPerHour;
        return integratedVolumeCubicMetres * v * v;
    }

    public static double VvsFanEnergyKilowattHours(double integratedVolumeCubicMetres, double cubicFlowMoment, double designFlowCubicMetresPerHour,
        double totalPressurePascal, double constantPressureFraction, double totalEfficiency)
    {
        RequireNonNegative(integratedVolumeCubicMetres, nameof(integratedVolumeCubicMetres)); RequireNonNegative(cubicFlowMoment, nameof(cubicFlowMoment));
        RequirePositive(designFlowCubicMetresPerHour, nameof(designFlowCubicMetresPerHour)); RequireNonNegative(totalPressurePascal, nameof(totalPressurePascal)); RequireEfficiency(totalEfficiency, nameof(totalEfficiency));
        var fp = Math.Clamp(constantPressureFraction, 0, 1);
        return totalPressurePascal * (fp * integratedVolumeCubicMetres + (1.0 - fp) * cubicFlowMoment / (designFlowCubicMetresPerHour * designFlowCubicMetresPerHour)) /
               (3600.0 * 1000.0 * totalEfficiency);
    }

    /// <summary>Temperature correction of the process-heating characteristic around the 20 C support.</summary>
    public static double ProcessHeatingAtSupplyTemperature(H5057CharacteristicValues row, double supplyTemperatureCelsius)
    {
        ArgumentNullException.ThrowIfNull(row);
        var g = supplyTemperatureCelsius switch
        {
            <= 14.0 => row.HeatingGradient10,
            <= 20.0 => row.HeatingGradient14,
            <= 28.0 => row.HeatingGradient28,
            <= 35.0 => row.HeatingGradient35,
            <= 42.0 => row.HeatingGradient42,
            _ => row.HeatingGradient50,
        };
        return Math.Max(0.0, row.HeatingAt20CWhPerCubicMetrePerHour + g * (supplyTemperatureCelsius - 20.0));
    }

    // REF9Y: retain the printed Eq.82–84 sign and expose the raw characteristic.
    public static H5057CoolingCharacteristicReceipt InspectCoolingCharacteristic(H5057CharacteristicValues row, double temperature, double dailyHours, double coolingUsageDays, double calendarDays, double operatingFlow, H5057HumidityRequirement humidity)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (!new[]{temperature, dailyHours, coolingUsageDays, calendarDays, operatingFlow, row.CoolingAt20CWhPerCubicMetrePerHour, row.CoolingGradient10, row.CoolingGradient14, row.CoolingGradient28}.All(double.IsFinite) || dailyHours<0 || dailyHours>24 || coolingUsageDays<0 || calendarDays<=0 || coolingUsageDays>calendarDays || operatingFlow<0)
            throw new ArgumentException("Invalid cooling characteristic boundary.");
        var active=dailyHours>0 && coolingUsageDays>0 && operatingFlow>0;
        var g=temperature<=14 ? row.CoolingGradient10 : temperature<=20 ? row.CoolingGradient14 : row.CoolingGradient28;
        var raw=row.CoolingAt20CWhPerCubicMetrePerHour-g*(20-temperature);
        var supported=!active || (temperature>10 && temperature<=28 && raw>=0);
        var q=ApplyOperatingTime(Math.Max(0,raw),dailyHours,coolingUsageDays,calendarDays,humidity==H5057HumidityRequirement.WithoutTolerance?H5057OperatingTimeCorrectionKind.CoolingWithoutHumidityTolerance:H5057OperatingTimeCorrectionKind.CoolingWithHumidityTolerance)*operatingFlow/1000;
        return new(temperature,raw,operatingFlow,q,active,supported);
    }

    public static double ProcessCoolingAtSupplyTemperature(H5057CharacteristicValues row, double supplyTemperatureCelsius)
    {
        ArgumentNullException.ThrowIfNull(row);
        var g = supplyTemperatureCelsius switch { <= 14.0 => row.CoolingGradient10, <= 20.0 => row.CoolingGradient14, _ => row.CoolingGradient28 };
        return Math.Max(0.0, row.CoolingAt20CWhPerCubicMetrePerHour - g * (20.0 - supplyTemperatureCelsius));
    }

    /// <summary>Daily operating-time correction polynomial of H 5057-1 section 8.3.2.</summary>
    public static double OperatingTimeCorrection(H5057OperatingTimeCorrectionKind kind, double dailyHours)
    {
        RequireNonNegative(dailyHours, nameof(dailyHours));
        var x = dailyHours - 12.0;
        var (b,c,d) = kind switch
        {
            H5057OperatingTimeCorrectionKind.Heating => (6.333e-3, -2.689e-4, 6.940e-6),
            H5057OperatingTimeCorrectionKind.CoolingWithHumidityTolerance => (-1.552e-2, -8.073e-4, -1.302e-5),
            H5057OperatingTimeCorrectionKind.CoolingWithoutHumidityTolerance => (-5.583e-3, -2.153e-4, -6.597e-5),
            H5057OperatingTimeCorrectionKind.Humidification => (0.0, 0.0, 0.0),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        return Math.Max(0.0, 1.0 + b*x + c*x*x + d*x*x*x);
    }

    public static double ApplyOperatingTime(double qAt12Hours, double dailyHours, double relevantUsageDays, double calendarDays, H5057OperatingTimeCorrectionKind kind)
    {
        RequireNonNegative(qAt12Hours, nameof(qAt12Hours)); RequireNonNegative(relevantUsageDays, nameof(relevantUsageDays)); RequirePositive(calendarDays, nameof(calendarDays));
        return qAt12Hours * dailyHours / 12.0 * OperatingTimeCorrection(kind, dailyHours) * relevantUsageDays / calendarDays;
    }

    public static double InterpolateRecovery(double lowerValue, double upperValue, double lowerFraction, double upperFraction, double actualFraction)
    {
        RequireFraction(lowerFraction, nameof(lowerFraction)); RequireFraction(upperFraction, nameof(upperFraction)); RequireFraction(actualFraction, nameof(actualFraction));
        if (upperFraction <= lowerFraction) throw new ArgumentException("Recovery support interval must be ascending.");
        var x = Math.Clamp((actualFraction - lowerFraction)/(upperFraction-lowerFraction), 0.0, 1.0);
        return lowerValue + x * (upperValue - lowerValue);
    }

    public static double DenormalizeCharacteristicKilowattHours(double characteristicWhPerCubicMetrePerHour, double effectiveAirChangePerHour, double conditionedVolumeCubicMetres)
    {
        RequireNonNegative(characteristicWhPerCubicMetrePerHour, nameof(characteristicWhPerCubicMetrePerHour)); RequireNonNegative(effectiveAirChangePerHour, nameof(effectiveAirChangePerHour)); RequireNonNegative(conditionedVolumeCubicMetres, nameof(conditionedVolumeCubicMetres));
        return characteristicWhPerCubicMetrePerHour * effectiveAirChangePerHour * conditionedVolumeCubicMetres / 1000.0;
    }

    public static double ApplySiteDegreeHourCorrection(double referenceEnergy, double siteDegreeHours, double referenceDegreeHours)
    {
        RequireNonNegative(referenceEnergy, nameof(referenceEnergy)); RequireNonNegative(siteDegreeHours, nameof(siteDegreeHours)); RequirePositive(referenceDegreeHours, nameof(referenceDegreeHours));
        return referenceEnergy * siteDegreeHours / referenceDegreeHours;
    }

    /// <summary>H 5057 cooling degree-hours approximation when heating degree-hours do not exceed 8000 K*h/M.</summary>
    public static double CoolingDegreeHoursFromHeatingDegreeHours(double heatingDegreeHours)
    {
        RequireNonNegative(heatingDegreeHours, nameof(heatingDegreeHours));
        if (heatingDegreeHours > 8000.0) return 0.0;
        var g = Eq103SignedPolynomial(heatingDegreeHours);
        return Math.Max(0.0, g);
    }

    // The printed Eq.103 polynomial is shared; the public general route retains its original domain.
    private static double Eq103SignedPolynomial(double gh) =>
        -5.250e-9*Math.Pow(gh,3) + 1.214e-4*Math.Pow(gh,2) - 9.496e-1*gh + 2529.0;

    /// <summary>Section 8.3.4 / Table 5. A zero denominator with positive site degree-hours is not extrapolated.
    /// Negative heating degree-hours fall outside the admitted approximation; return null in that case.</summary>
    public static H5057SiteCharacteristicReceipt SiteCharacteristicCandidate(int month, double indoorTemperature,
        double outdoorTemperature, double calendarDays, double heatingEnergy, double coolingEnergy, double steamEnergy)
        => SiteCharacteristicCore(month,indoorTemperature,outdoorTemperature,calendarDays,heatingEnergy,coolingEnergy,steamEnergy,false);

    // Only the independently checked H5057SignedCoolingClimate boundary can call this route.
    internal static H5057SiteCharacteristicReceipt SiteCharacteristicCoolingOnly(int month,double indoorTemperature,
        double outdoorTemperature,double calendarDays,double heatingEnergy,double coolingEnergy,double steamEnergy)
        => SiteCharacteristicCore(month,indoorTemperature,outdoorTemperature,calendarDays,heatingEnergy,coolingEnergy,steamEnergy,true);

    private static H5057SiteCharacteristicReceipt SiteCharacteristicCore(int month,double indoorTemperature,
        double outdoorTemperature,double calendarDays,double heatingEnergy,double coolingEnergy,double steamEnergy,bool signedCoolingOnly)
    {
        double[] heatingBase = {17046,12338,10093,7682,3589,1489,197,1035,3885,7102,11627,15447};
        double[] coolingBase = {0,0,0,75,200,1620,1954,2223,321,19,0,0};
        if (month < 0 || month >= 12 || !double.IsFinite(indoorTemperature) || !double.IsFinite(outdoorTemperature))
            throw new ArgumentOutOfRangeException(nameof(month));
        RequirePositive(calendarDays, nameof(calendarDays));
        RequireNonNegative(heatingEnergy, nameof(heatingEnergy)); RequireNonNegative(coolingEnergy, nameof(coolingEnergy));
        RequireNonNegative(steamEnergy, nameof(steamEnergy));
        var gh = (indoorTemperature-outdoorTemperature)*calendarDays*24.0;
        if (gh < 0)
        {
            if (!signedCoolingOnly || heatingEnergy!=0 || steamEnergy!=0 || !double.IsFinite(gh))
                return new(gh,0,null,null,steamEnergy);
            var signedGc=Eq103SignedPolynomial(gh);
            if(!double.IsFinite(signedGc)||signedGc<0)
                return new(gh,signedGc,null,null,steamEnergy);
            // Do not infer a cooling characteristic where Table 5 has no support.
            // Keep the existing zero-denominator guard, even for zero energy when Gc>0.
            double? signedCool=coolingBase[month]>0
                ? ApplySiteDegreeHourCorrection(coolingEnergy,signedGc,coolingBase[month])
                : signedGc==0&&coolingEnergy==0?0.0:null;
            if(signedCool.HasValue&&!double.IsFinite(signedCool.Value))signedCool=null;
            return new(gh,signedGc,0.0,signedCool,0.0);
        }
        var gc = CoolingDegreeHoursFromHeatingDegreeHours(gh);
        double? cooling = coolingBase[month] > 0 ? ApplySiteDegreeHourCorrection(coolingEnergy,gc,coolingBase[month])
            : gc == 0 && coolingEnergy == 0 ? 0.0 : null;
        return new(gh,gc,ApplySiteDegreeHourCorrection(heatingEnergy,gh,heatingBase[month]),cooling,steamEnergy);
    }

    public static double SensibleConditioningKilowattHours(double volumeFlowCubicMetresPerHour, double hours, double temperatureDifferenceKelvin, double recoveryEfficiency)
    {
        RequireNonNegative(volumeFlowCubicMetresPerHour, nameof(volumeFlowCubicMetresPerHour)); RequireNonNegative(hours, nameof(hours));
        var dT = Math.Max(0.0, temperatureDifferenceKelvin); var eta = Math.Clamp(recoveryEfficiency, 0.0, 1.0);
        return 0.34 * volumeFlowCubicMetresPerHour * hours * dT * (1.0 - eta) / 1000.0;
    }


    /// <summary>
    /// H 5057-1 Eq. (104): monthly air-heating correction for process airflow above hygienic
    /// air renewal. Night-ventilation subtraction is accepted only from an explicit monthly-day input;
    /// no demand- or target-derived usage-day proxy is introduced.
    /// </summary>
    public static double Eq104AirHeatingDemandCorrection(
        double totalRltVolumeFlowCubicMetresPerHour,
        double hygienicVolumeFlowCubicMetresPerHour,
        double nightVentilationVolumeFlowCubicMetresPerHour,
        double nightVentilationDays,
        double calendarDays,
        double dailyRltHours,
        double usageDays,
        double indoorHeatingTemperatureCelsius,
        double monthlyOutdoorTemperatureCelsius,
        double heatRecoveryFraction,
        double volumetricHeatCapacityWhPerCubicMetreKelvin = 0.34)
    {
        RequireNonNegative(totalRltVolumeFlowCubicMetresPerHour, nameof(totalRltVolumeFlowCubicMetresPerHour));
        RequireNonNegative(hygienicVolumeFlowCubicMetresPerHour, nameof(hygienicVolumeFlowCubicMetresPerHour));
        RequireNonNegative(nightVentilationVolumeFlowCubicMetresPerHour, nameof(nightVentilationVolumeFlowCubicMetresPerHour));
        RequireNonNegative(nightVentilationDays, nameof(nightVentilationDays));
        RequirePositive(calendarDays, nameof(calendarDays));
        if (nightVentilationDays > calendarDays + 1e-9) throw new ArgumentOutOfRangeException(nameof(nightVentilationDays));
        RequireNonNegative(dailyRltHours, nameof(dailyRltHours));
        RequireNonNegative(usageDays, nameof(usageDays));
        if (usageDays > calendarDays + 1e-9) throw new ArgumentOutOfRangeException(nameof(usageDays));
        if (!double.IsFinite(indoorHeatingTemperatureCelsius)) throw new ArgumentOutOfRangeException(nameof(indoorHeatingTemperatureCelsius));
        if (!double.IsFinite(monthlyOutdoorTemperatureCelsius)) throw new ArgumentOutOfRangeException(nameof(monthlyOutdoorTemperatureCelsius));
        RequireFraction(heatRecoveryFraction, nameof(heatRecoveryFraction));
        RequirePositive(volumetricHeatCapacityWhPerCubicMetreKelvin, nameof(volumetricHeatCapacityWhPerCubicMetreKelvin));

        var excessFlow = totalRltVolumeFlowCubicMetresPerHour
                         - hygienicVolumeFlowCubicMetresPerHour
                         - nightVentilationVolumeFlowCubicMetresPerHour * nightVentilationDays / calendarDays;
        if (excessFlow < -1e-9)
            throw new InvalidOperationException("EAW-H5057-EQ104-001: Eq.(104) produced a negative process-airflow remainder; source inputs are inconsistent.");
        excessFlow = Math.Max(0.0, excessFlow);
        var deltaTemperature = Math.Max(0.0, indoorHeatingTemperatureCelsius - monthlyOutdoorTemperatureCelsius);
        return excessFlow * volumetricHeatCapacityWhPerCubicMetreKelvin / 1000.0
               * dailyRltHours * usageDays * deltaTemperature * (1.0 - heatRecoveryFraction);
    }

    private static void RequireNonNegative(double value, string name) { if (!double.IsFinite(value) || value < 0.0) throw new ArgumentOutOfRangeException(name); }
    private static void RequirePositive(double value, string name) { if (!double.IsFinite(value) || value <= 0.0) throw new ArgumentOutOfRangeException(name); }
    private static void RequireFraction(double value, string name) { if (!double.IsFinite(value) || value < 0.0 || value > 1.0) throw new ArgumentOutOfRangeException(name); }
    private static void RequireEfficiency(double value, string name) { if (!double.IsFinite(value) || value <= 0.0 || value > 1.0) throw new ArgumentOutOfRangeException(name); }
}

public enum H5057OperatingTimeCorrectionKind
{
    Heating,
    CoolingWithHumidityTolerance,
    CoolingWithoutHumidityTolerance,
    Humidification,
}
