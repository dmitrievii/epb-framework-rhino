namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>
/// Source-facing H 5056-1:2025 §15 CHP/KWK equation boundary introduced in Phase 5.8.
/// The H 5056-2 Table-58 hydrogen-fuel-cell preset is intentionally NOT executable here because
/// the combined system is declared modulating, individual-device control is unresolved,
/// and H 5056-1 Table 68 prints no fuel-cell 50 %-load C/D data.
/// No Table-59 target-derived coefficient is admitted.
/// </summary>
public static class H5056ChpSourceSemantics
{
    public const string Section15ProfileId = "AT2025-H5056-CHP-SECTION15-SOURCE-EQUATIONS-v1";
    public const string Table58BlockedProfileId = "AT2025-H5056-TABLE58-FUELCELL-MODULATION-BLOCKED-v1";
    public const string Table58BlockerCode = "EAW-H5056-CHP-044";

    public static bool ProductionExecutionAllowedForPreset(H5056HeatingDhwPreset preset) =>
        preset != H5056HeatingDhwPreset.EfhHydrogenFuelCell;

    public static IReadOnlyList<string> OpenFindingIdsForPreset(H5056HeatingDhwPreset preset) =>
        preset == H5056HeatingDhwPreset.EfhHydrogenFuelCell
            ? new[] { "AUD-H5056-044", "AUD-H5056-045", "AUD-H5056-046", "AUD-H5056-047" }
            : Array.Empty<string>();

    public static void RequireProductionExecutionAllowed(H5056HeatingDhwPreset preset)
    {
        if (!ProductionExecutionAllowedForPreset(preset))
            throw new H5056SourceUnavailableException(
                $"{Table58BlockerCode}: H 5056-2 Table 58 marks the combined system as modulating; individual CHP control is unresolved, " +
                "but H 5056-1 Table 68 supplies no fuel-cell C/D values for the 50 %-load efficiencies required " +
                "by Eq.(286)/(287) and Eq.(309)/(310). The former heuristic/target-derived route is prohibited.");
    }

    /// <summary>Table-68 full-load efficiency identity: eta_g = eta_e + eta_t.</summary>
    public static H5056ChpEfficiencyPoint Table68FuelCellFullLoad(double nominalThermalPowerKilowatts)
    {
        if (!double.IsFinite(nominalThermalPowerKilowatts) || nominalThermalPowerKilowatts <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(nominalThermalPowerKilowatts));
        var overall = (80.0 + 1.5 * Math.Log10(nominalThermalPowerKilowatts)) / 100.0;
        var electrical = overall * H5056ChpElectricalRatioAuthority.Table68FuelCellGPercent / 100.0;
        return new H5056ChpEfficiencyPoint(overall, electrical, overall - electrical).Validate();
    }

    /// <summary>Eq.(292): combined operating time for non-modulating CHP.</summary>
    public static double Eq292CombinedOperatingTimeHours(double requiredCombinedHeatKilowattHours, double nominalThermalPowerKilowatts)
    {
        RequireNonNegative(requiredCombinedHeatKilowattHours, nameof(requiredCombinedHeatKilowattHours));
        RequirePositive(nominalThermalPowerKilowatts, nameof(nominalThermalPowerKilowatts));
        return requiredCombinedHeatKilowattHours / nominalThermalPowerKilowatts;
    }

    /// <summary>Eq.(297): combined monthly load factor.</summary>
    public static double Eq297CombinedLoadFactor(double requiredCombinedHeatKilowattHours, double usageDays, double operatingHoursPerDay, double nominalThermalPowerKilowatts)
    {
        RequireNonNegative(requiredCombinedHeatKilowattHours, nameof(requiredCombinedHeatKilowattHours));
        RequirePositive(nominalThermalPowerKilowatts, nameof(nominalThermalPowerKilowatts));
        RequirePositive(usageDays, nameof(usageDays));
        RequirePositive(operatingHoursPerDay, nameof(operatingHoursPerDay));
        var f = requiredCombinedHeatKilowattHours / (usageDays * operatingHoursPerDay * nominalThermalPowerKilowatts);
        if (f > 1.0 + 1e-12)
            throw new InvalidOperationException("EAW-H5056-CHP-RUNTIME: required CHP heat exceeds the available monthly nominal-thermal runtime.");
        return Math.Clamp(f, 0.0, 1.0);
    }

    /// <summary>
    /// Eq.(285), non-modulating combined CHP loss. Generated electricity is not included in the
    /// loss term; the equation uses the total/overall efficiency exactly for that reason.
    /// </summary>
    public static double Eq285CombinedLossNonModulating(
        double nominalThermalPowerKilowatts,
        double operatingTimeHours,
        double availableTimeHours,
        double higherToLowerHeatingValueRatio,
        double overallEfficiencyAtFullLoad,
        double standbyLossCoefficient)
    {
        RequirePositive(nominalThermalPowerKilowatts, nameof(nominalThermalPowerKilowatts));
        RequireNonNegative(operatingTimeHours, nameof(operatingTimeHours));
        RequireNonNegative(availableTimeHours, nameof(availableTimeHours));
        RequirePositive(higherToLowerHeatingValueRatio, nameof(higherToLowerHeatingValueRatio));
        RequireEfficiency(overallEfficiencyAtFullLoad, nameof(overallEfficiencyAtFullLoad));
        RequireNonNegative(standbyLossCoefficient, nameof(standbyLossCoefficient));
        if (operatingTimeHours > availableTimeHours + 1e-12)
            throw new InvalidOperationException("EAW-H5056-CHP-RUNTIME: Eq.(292) operating time exceeds the available combined-operation duration.");
        return Math.Max(0.0, nominalThermalPowerKilowatts * (
            operatingTimeHours * (higherToLowerHeatingValueRatio / overallEfficiencyAtFullLoad - 1.0)
            + standbyLossCoefficient * (availableTimeHours - operatingTimeHours)));
    }

    /// <summary>Eq.(306), non-modulating combined CHP electricity generation.</summary>
    public static double Eq306CombinedElectricityGeneration(
        double nominalThermalPowerKilowatts,
        double electricalEfficiencyAtFullLoad,
        double thermalEfficiencyAtFullLoad,
        double operatingTimeHours)
    {
        RequirePositive(nominalThermalPowerKilowatts, nameof(nominalThermalPowerKilowatts));
        RequireEfficiency(electricalEfficiencyAtFullLoad, nameof(electricalEfficiencyAtFullLoad));
        RequireEfficiency(thermalEfficiencyAtFullLoad, nameof(thermalEfficiencyAtFullLoad));
        RequireNonNegative(operatingTimeHours, nameof(operatingTimeHours));
        return nominalThermalPowerKilowatts * electricalEfficiencyAtFullLoad / thermalEfficiencyAtFullLoad * operatingTimeHours;
    }

    /// <summary>
    /// Source-exact non-modulating combined §15 state. This method is intentionally separate from
    /// the blocked Table-58 preset and can be used only when a project supplies a non-modulating
    /// physical CHP definition with all required efficiencies/standby data.
    /// </summary>
    public static H5056ChpCombinedMonthResult CalculateNonModulatingCombinedMonth(
        double requiredCombinedHeatKilowattHours,
        double nominalThermalPowerKilowatts,
        double usageDays,
        H5056ChpEfficiencyPoint fullLoad,
        double higherToLowerHeatingValueRatio,
        double standbyLossCoefficient)
    {
        fullLoad.Validate();
        RequireNonNegative(requiredCombinedHeatKilowattHours, nameof(requiredCombinedHeatKilowattHours));
        var available = usageDays * 24.0; // §15.4: combined th,d = 24 h.
        if (requiredCombinedHeatKilowattHours <= 0.0)
            return new(0, 0, 0, 0, 0, true, Section15ProfileId);
        var t = Eq292CombinedOperatingTimeHours(requiredCombinedHeatKilowattHours, nominalThermalPowerKilowatts);
        var f = Eq297CombinedLoadFactor(requiredCombinedHeatKilowattHours, usageDays, 24.0, nominalThermalPowerKilowatts);
        var loss = Eq285CombinedLossNonModulating(nominalThermalPowerKilowatts, t, available,
            higherToLowerHeatingValueRatio, fullLoad.OverallEfficiency, standbyLossCoefficient);
        var electricity = Eq306CombinedElectricityGeneration(nominalThermalPowerKilowatts,
            fullLoad.ElectricalEfficiency, fullLoad.ThermalEfficiency, t);
        // Carrier conservation identity for the §15 result: generated electricity is a co-product,
        // never part of the thermal loss (AUD-H5056-043).
        var finalFuel = requiredCombinedHeatKilowattHours + loss + electricity;
        return new(requiredCombinedHeatKilowattHours, loss, electricity, finalFuel, f, true, Section15ProfileId);
    }

    public static H5056ChpCombinedMonthResult CalculateModulatingCombinedMonthBlocked() =>
        throw new InvalidOperationException(
            $"{Table58BlockerCode}: a source-exact modulating combined CHP calculation requires the 50 %-load " +
            "overall/electrical/thermal efficiencies used by Eq.(286)/(287) and Eq.(309)/(310). They are not " +
            "available for the Table-68 fuel-cell row and are not inferred from H 5056-2 targets.");

    private static void RequireNonNegative(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0.0) throw new ArgumentOutOfRangeException(name);
    }
    private static void RequirePositive(double value, string name)
    {
        if (!double.IsFinite(value) || value <= 0.0) throw new ArgumentOutOfRangeException(name);
    }
    private static void RequireEfficiency(double value, string name)
    {
        if (!double.IsFinite(value) || value <= 0.0 || value > 1.5) throw new ArgumentOutOfRangeException(name);
    }
}

public sealed record H5056ChpEfficiencyPoint(
    double OverallEfficiency,
    double ElectricalEfficiency,
    double ThermalEfficiency)
{
    public H5056ChpEfficiencyPoint Validate()
    {
        if (!double.IsFinite(OverallEfficiency) || OverallEfficiency <= 0.0 || OverallEfficiency > 1.5)
            throw new ArgumentOutOfRangeException(nameof(OverallEfficiency));
        if (!double.IsFinite(ElectricalEfficiency) || ElectricalEfficiency < 0.0 || ElectricalEfficiency > 1.5)
            throw new ArgumentOutOfRangeException(nameof(ElectricalEfficiency));
        if (!double.IsFinite(ThermalEfficiency) || ThermalEfficiency <= 0.0 || ThermalEfficiency > 1.5)
            throw new ArgumentOutOfRangeException(nameof(ThermalEfficiency));
        if (Math.Abs(OverallEfficiency - ElectricalEfficiency - ThermalEfficiency) > 1e-9)
            throw new InvalidOperationException("EAW-H5056-CHP-EFFICIENCY: Table-68 CHP efficiency identity eta_g = eta_e + eta_t is violated.");
        return this;
    }
}

public sealed record H5056ChpCombinedMonthResult(
    double RequiredCombinedHeatKilowattHours,
    double GenerationLossKilowattHours,
    double ElectricalGenerationKilowattHours,
    double FinalFuelEnergyKilowattHours,
    double LoadFactor,
    bool SourceClosed,
    string SourceProfileId)
{
    public double CarrierConservationResidualKilowattHours =>
        FinalFuelEnergyKilowattHours - RequiredCombinedHeatKilowattHours - ElectricalGenerationKilowattHours - GenerationLossKilowattHours;
}
