using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5057_1;

public enum H5057SystemKind { None, AirRenewal, ConstantVolumeProcess, VariableVolumeProcess }
public enum H5057ConditioningKind { None, Heating, HeatingHumidificationCooling }
public enum H5057HumidityRequirement { None, WithTolerance, WithoutTolerance }
public enum H5057HumidifierKind { None, Evaporative, Steam }
public enum H5057EvaporativeHumidifierType { ContactOrTrickle, RecirculatingSpray, HighPressure }
public enum H5057EvaporativeControlKind { Unregulated, ValveControlled, Cycled, SpeedControlled }
public enum H5057SteamHumidifierTechnology
{
    ElectricElectrodeOrResistance,
    GasRawWaterCondensingBased,
    OilRawWaterCondensingBased,
    DistrictSteamWithoutJacket,
    DistrictSteamWithJacket,
}
public enum H5057HeatRecoveryKind { None, Heat, HeatAndMoisture }


public enum H5057AirHeatingTopology
{
    None,
    CentralOutdoorAirIndirect,
    CentralOutdoorAirDirect,
    CentralOutdoorAirCombined,
    CentralMixedAir,
    CentralRecirculation,
}

public enum H5057AirDistributionLossKind
{
    InsideConditionedZone,
    OutsideConditionedExactSurface,
    OutsideConditionedInsulatedDefault,
    OutsideConditionedUnknownInsulationDefault,
}

public enum H5057FrostPreheaterControlKind { None, Uncontrolled, Controlled }

public sealed record H5057AirHeatingDefinition(
    H5057AirHeatingTopology Topology,
    H5057AirDistributionLossKind DistributionLossKind = H5057AirDistributionLossKind.InsideConditionedZone,
    double EmissionEfficiency = 1.0,
    double TransferEfficiency = 0.95,
    double? ExternalDuctSurfaceAreaSquareMetres = null,
    double? DirectSecondStageShare = null,
    bool SourceInputsClosed = false,
    string SourceNote = "H 5056-1 §11 physical air-heating topology")
{
    public H5057AirHeatingDefinition Validate()
    {
        if (!double.IsFinite(EmissionEfficiency) || EmissionEfficiency <= 0.0 || EmissionEfficiency > 1.0)
            throw new ArgumentOutOfRangeException(nameof(EmissionEfficiency));
        if (!double.IsFinite(TransferEfficiency) || TransferEfficiency <= 0.0 || TransferEfficiency > 1.0)
            throw new ArgumentOutOfRangeException(nameof(TransferEfficiency));
        if (DistributionLossKind == H5057AirDistributionLossKind.OutsideConditionedExactSurface &&
            (!ExternalDuctSurfaceAreaSquareMetres.HasValue || !double.IsFinite(ExternalDuctSurfaceAreaSquareMetres.Value) || ExternalDuctSurfaceAreaSquareMetres.Value < 0.0))
            throw new ArgumentException("Exact outside-conditioned air-distribution loss requires a finite non-negative duct surface area.");
        if (DirectSecondStageShare is { } share && (!double.IsFinite(share) || share < 0.0 || share > 1.0))
            throw new ArgumentOutOfRangeException(nameof(DirectSecondStageShare));
        return this;
    }
}

public sealed record H5057FrostProtectionInterval(
    double OutdoorTemperatureCelsius,
    double DurationHours)
{
    public H5057FrostProtectionInterval Validate()
    {
        if (!double.IsFinite(OutdoorTemperatureCelsius)) throw new ArgumentOutOfRangeException(nameof(OutdoorTemperatureCelsius));
        if (!double.IsFinite(DurationHours) || DurationHours < 0.0) throw new ArgumentOutOfRangeException(nameof(DurationHours));
        return this;
    }
}

public sealed record H5057FrostProtectionDefinition(
    H5057FrostPreheaterControlKind ControlKind,
    bool Residential,
    double? HeatRecoveryEfficiencyOrFraction = null,
    double? AirLeakageEfficiency = null,
    double? VolumeFlowCubicMetresPerHour = null,
    double? DesignOutdoorTemperatureCelsius = null,
    double GroundTemperatureCorrectionKelvin = 5.0,
    double FrostSpreadingKelvin = 14.0,
    double? ExplicitUncontrolledRuntimeHours = null,
    IReadOnlyList<IReadOnlyList<H5057FrostProtectionInterval>>? MonthlyControlledIntervals = null,
    bool SourceInputsClosed = false,
    string SourceNote = "H 5056-1 Eq.(190)-(196) frost-protection topology")
{
    public H5057FrostProtectionDefinition Validate()
    {
        if (ControlKind == H5057FrostPreheaterControlKind.None) return this;
        if (!HeatRecoveryEfficiencyOrFraction.HasValue || !double.IsFinite(HeatRecoveryEfficiencyOrFraction.Value) || HeatRecoveryEfficiencyOrFraction.Value < 0.0 || HeatRecoveryEfficiencyOrFraction.Value > 1.0)
            throw new ArgumentException("Frost protection requires the source-closed heat-recovery efficiency/fraction used by Eq. (190)/(191).");
        if (!AirLeakageEfficiency.HasValue || !double.IsFinite(AirLeakageEfficiency.Value) || AirLeakageEfficiency.Value < 0.0 || AirLeakageEfficiency.Value > 1.0)
            throw new ArgumentException("Frost protection requires the Eq. (193) eta_L factor separately from the heat-recovery efficiency.");
        if (!VolumeFlowCubicMetresPerHour.HasValue || !double.IsFinite(VolumeFlowCubicMetresPerHour.Value) || VolumeFlowCubicMetresPerHour.Value <= 0.0)
            throw new ArgumentException("Frost protection requires a positive volume flow.");
        if (!DesignOutdoorTemperatureCelsius.HasValue || !double.IsFinite(DesignOutdoorTemperatureCelsius.Value))
            throw new ArgumentException("Frost protection requires a finite design outdoor temperature.");
        if (!double.IsFinite(GroundTemperatureCorrectionKelvin) || GroundTemperatureCorrectionKelvin < 0.0)
            throw new ArgumentOutOfRangeException(nameof(GroundTemperatureCorrectionKelvin));
        if (!double.IsFinite(FrostSpreadingKelvin) || FrostSpreadingKelvin <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(FrostSpreadingKelvin));
        if (ControlKind == H5057FrostPreheaterControlKind.Uncontrolled &&
            (!ExplicitUncontrolledRuntimeHours.HasValue || !double.IsFinite(ExplicitUncontrolledRuntimeHours.Value) || ExplicitUncontrolledRuntimeHours.Value < 0.0))
            throw new InvalidOperationException("EAW-H5056-AIR-030: Eq.(192) uncontrolled frost protection requires an explicit source-bound runtime; the incorrect source cross-reference is not guessed.");
        if (ControlKind == H5057FrostPreheaterControlKind.Controlled)
        {
            if (MonthlyControlledIntervals is null || MonthlyControlledIntervals.Count != 12)
                throw new InvalidOperationException("EAW-H5056-AIR-030: Eq.(196) controlled frost protection requires 12 explicit source-bound temperature-duration interval sets.");
            foreach (var month in MonthlyControlledIntervals)
                foreach (var interval in month) interval.Validate();
        }
        return this;
    }
}

/// <summary>
/// Canonical physical humidifier topology required by H 5056-1 Tables 61/62. Phase 5.1 adds the
/// contract only; Eq. (258)-(260) end-to-end arithmetic is repaired in Phase 5.6.
/// </summary>
public sealed record H5057HumidifierDefinition(
    H5057HumidifierKind Kind,
    H5057HumidityRequirement Requirement,
    H5057EvaporativeHumidifierType? EvaporativeType = null,
    H5057EvaporativeControlKind? EvaporativeControl = null,
    double? HumiditySetpointGramsPerKilogram = null,
    H5057SteamHumidifierTechnology? SteamTechnology = null,
    bool SourceInputsClosed = false,
    string SourceNote = "H 5056-1 Table 61/62 humidifier topology")
{
    public H5057HumidifierDefinition Validate()
    {
        if (Kind == H5057HumidifierKind.None)
        {
            if (Requirement != H5057HumidityRequirement.None) throw new ArgumentException("Humidity requirement requires a humidifier topology.");
            return this;
        }
        if (Requirement == H5057HumidityRequirement.None) throw new ArgumentException("Humidifier topology requires a humidity requirement.");
        if (Kind == H5057HumidifierKind.Evaporative)
        {
            if (EvaporativeType is null || EvaporativeControl is null || !HumiditySetpointGramsPerKilogram.HasValue)
                throw new ArgumentException("Evaporative humidifier requires Table-61 type, control and humidity setpoint.");
            if (!double.IsFinite(HumiditySetpointGramsPerKilogram.Value) || HumiditySetpointGramsPerKilogram.Value <= 0.0)
                throw new ArgumentOutOfRangeException(nameof(HumiditySetpointGramsPerKilogram));
            if (SteamTechnology is not null) throw new ArgumentException("Evaporative humidifier cannot define a steam technology.");
        }
        if (Kind == H5057HumidifierKind.Steam)
        {
            if (SteamTechnology is null) throw new ArgumentException("Steam humidifier requires a Table-62 technology.");
            if (EvaporativeType is not null || EvaporativeControl is not null) throw new ArgumentException("Steam humidifier cannot define Table-61 evaporative topology.");
        }
        return this;
    }

    public static H5057HumidifierDefinition None { get; } = new(H5057HumidifierKind.None, H5057HumidityRequirement.None);
}
public enum H5057DailySchedule { Hours24 = 0, Hours12 = 1, Hours7 = 2 }
public enum H5057SfpUsageClass
{
    Unspecified,
    RoomSingleUnit,
    SingleFamilyOrDecentralizedMultiFamily,
    CentralMultiFamily,
    NonResidentialUpTo15000SquareMetres,
    NonResidentialAbove15000SquareMetres,
}

/// <summary>One H 5057 process-conditioning characteristic row.</summary>
public sealed record H5057CharacteristicValues(
    double HeatingAt20CWhPerCubicMetrePerHour,
    double HeatingGradient10,
    double HeatingGradient14,
    double HeatingGradient28,
    double HeatingGradient35,
    double HeatingGradient42,
    double HeatingGradient50,
    double SteamHumidificationWhPerCubicMetrePerHour,
    double CoolingAt20CWhPerCubicMetrePerHour,
    double CoolingGradient10,
    double CoolingGradient14,
    double CoolingGradient28);

/// <summary>
/// Current canonical physical H 5057 system contract. Published H 5057-2 result vectors never enter production calculations.
/// This development branch does not preserve obsolete constructor/API shapes; all callers use the current typed contract.
/// </summary>
/// <summary>Correlation of profile rows to one existing physical RLT owner. CAV runtime is an explicit common operating calendar, never inferred from independent branch hours.</summary>
public sealed record H5057SharedFanOwner(string OwnerKey,double DesignFlow,IReadOnlyList<string> ZoneIds,IReadOnlyList<double>? CommonCavHours=null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5057CommonCavCalendar? CommonCavCalendar { get; init; }
}

public sealed record H5057RltDefinition(
    VentilationId VentilationId,
    H5057SystemKind SystemKind,
    H5057ConditioningKind Conditioning,
    string SourceId,
    double? MaximumVolumeFlowCubicMetresPerHour = null,
    double? SupplySpecificFanPowerWattsPerCubicMetrePerSecond = null,
    double? ExtractSpecificFanPowerWattsPerCubicMetrePerSecond = null,
    double? SupplyPressureRisePascal = null,
    double? ExtractPressureRisePascal = null,
    double? SupplyFanEfficiency = null,
    double? ExtractFanEfficiency = null,
    double? ConstantPressureFractionSupply = null,
    double? ConstantPressureFractionExtract = null,
    double HeatingSupplyTemperatureLimitCelsius = 35.0,
    double CoolingSupplyTemperatureLimitCelsius = 17.0,
    bool SourceInputsClosed = false,
    string SourceNote = "Project-specific H 5057 definition",
    H5057HumidifierDefinition? Humidifier = null,
    H5057HeatRecoveryKind HeatRecoveryKind = H5057HeatRecoveryKind.None,
    double? HeatRecoveryFraction = null,
    double? MoistureRecoveryFraction = null,
    double GroundHeatExchangerHeatingEfficiency = 0.0,
    double GroundHeatExchangerCoolingEfficiency = 0.0,
    int? ProcessCharacteristicVariantNumber = null,
    H5057SfpUsageClass SfpUsageClass = H5057SfpUsageClass.Unspecified,
    bool UseNormativeDefaultSfp = false,
    double? DailyRltHoursOverride = null,
    double? NightVentilationAirChangePerHourOverride = null,
    double? DailyNightVentilationHoursOverride = null,
    bool UseAnnualProcessCharacteristic = false,
    IReadOnlyList<H5057CharacteristicValues>? MonthlyProcessCharacteristics = null)
{
    /// <summary>Explicit residential declaration: mechanical night ventilation required under H 5057 Annex A. Null is unresolved, not false.</summary>
    public bool? ResidentialMechanicalNightVentilation { get; init; }
    /// <summary>Same declared installation, disjoint normal/night operating times, no competing owner; explicit conditional route.</summary>
    public bool ResidentialAnnualFanBoundaryConfirmed { get; init; }
    /// <summary>B12C validation-only alternative: use equipment-independent HWB month state for the residential fan allocation. Does not change thermal demand or the H5056 period.</summary>
    public bool DiagnosticEquipmentIndependentHeatingDays { get; init; }
    public H5057AirHeatingDefinition? AirHeating { get; init; }
    public H5057FrostProtectionDefinition? FrostProtection { get; init; }
    /// <summary>Exact monthly night-ventilation use days for H 5057 Eq.(104); null means unavailable.</summary>
    public IReadOnlyList<double>? MonthlyNightVentilationDays { get; init; }
    /// <summary>Project-declared automatic night operation, with explicit disjoint monthly
    /// schedule. Use Eq. (6)/(12) total airflow for B 8110, not the legacy maximum proxy.
    /// Limited to fully mechanical, single-zone LE/KVS. VVS remains independently gated.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool UseDeclaredNightBuildingTransfer { get; init; }
    /// <summary>Calendar derived by coupled REF11C execution, limited to its actual thermal state.
    /// May not be reused as a user-declared source or transferred to another H5050 state.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsCoupledNightCalendar { get; init; }
    /// <summary>Bounded prose or uncooled counterfactual; explicitly non-statutory even if a later comparison happens to agree.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsComparativeNightCalendar { get; init; }
    /// <summary>Catalog worst-case characteristic rows at the actual site, Eq. (99)-(103).
    /// Explicit site rows and this conversion are mutually exclusive.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool UseCatalogSiteClimateConversion { get; init; }
    /// <summary>REF9X candidate: load-resolved KVS process temperatures and climate conversion in both climate bases. Explicit opt-in; legacy site conversion alone is unchanged.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool UseLoadResolvedKvsCharacteristics { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5057SharedFanOwner? SharedFanOwner { get; init; }

    public H5057HumidityRequirement HumidityRequirement => Humidifier?.Requirement ?? H5057HumidityRequirement.None;
    public H5057HumidifierKind HumidifierKind => Humidifier?.Kind ?? H5057HumidifierKind.None;
}


/// <summary>
/// H 5057-1 section 5.2 monthly operating-period hand-off. The heating-day vector dHeiz is an
/// upstream H 5056 quantity; H 5057 derives RLT heating/cooling days and usage-day shares from it.
/// Validation targets are never a source for this contract.
/// </summary>
public sealed record H5057OperatingPeriodSchedule(
    ZoneId ZoneId,
    IReadOnlyList<double> CalendarDays,
    IReadOnlyList<double> UsageDays,
    IReadOnlyList<double>? HeatingDays,
    bool SourceInputsClosed,
    string SourceNote)
{
    public static H5057OperatingPeriodSchedule Unresolved(ZoneId zoneId, IReadOnlyList<double> calendarDays, IReadOnlyList<double> usageDays, string sourceNote) =>
        new(zoneId, calendarDays.ToArray(), usageDays.ToArray(), null, false, sourceNote);

    public H5057OperatingPeriodSchedule Validate()
    {
        if (CalendarDays.Count != 12 || UsageDays.Count != 12 || (HeatingDays is not null && HeatingDays.Count != 12))
            throw new ArgumentException("H 5057 operating-period schedules require exactly 12 monthly values.");
        for (var m = 0; m < 12; m++)
        {
            var d = CalendarDays[m];
            var dNutz = UsageDays[m];
            if (!double.IsFinite(d) || d <= 0.0) throw new ArgumentOutOfRangeException(nameof(CalendarDays));
            if (!double.IsFinite(dNutz) || dNutz < 0.0 || dNutz > d + 1e-9) throw new ArgumentOutOfRangeException(nameof(UsageDays));
            if (HeatingDays is { } h)
            {
                if (!double.IsFinite(h[m]) || h[m] < 0.0 || h[m] > d + 1e-9) throw new ArgumentOutOfRangeException(nameof(HeatingDays));
            }
        }
        if (SourceInputsClosed && HeatingDays is null)
            throw new ArgumentException("A source-closed H 5057 operating-period schedule must contain dHeiz.");
        return this;
    }
}

public sealed record H5057OperatingPeriodMonthResult(
    double CalendarDays,
    double UsageDays,
    double? HeatingDays,
    double? RltHeatingDays,
    double? RltCoolingDays,
    double? UsageDaysHeating,
    double? UsageDaysCooling);

public sealed record H5057ZoneOperatingPeriodResult(
    ZoneId ZoneId,
    IReadOnlyList<H5057OperatingPeriodMonthResult> Months,
    bool SourceInputsClosed,
    string MappingState,
    string SourceNote);

/// <summary>Monthly fan diagnostic: separate fan owners; volume in m³, cubic moment in (m³/h)³·h.</summary>
public sealed record H5057MonthlyFanReceipt(double DesignFlow, double IntegratedVolume, double CubicFlowMoment,
    double SupplyEnergy, double ExtractEnergy, double NightHours, double NightVolume, double HeatingFraction,
    bool NightScheduleResolved)
{
    public double SupplyHeatingEnergy { get; init; }
    public double SupplyCoolingEnergy { get; init; }
}

/// <summary>Eq. (99)-(103) candidate using catalog worst-case characteristics. Null means undefined source boundary.</summary>
public sealed record H5057CoolingCharacteristicReceipt(double Temperature, double RawCharacteristic, double OperatingFlow, double CandidateEnergy, bool Active, bool SourceSupported);

public sealed record H5057SiteCharacteristicReceipt(double HeatingDegreeHours, double CoolingDegreeHours,
    double? SiteHeatingEnergy, double? SiteCoolingEnergy, double SiteSteamEnergy);

public sealed record H5057ZoneResult(
    ZoneId ZoneId,
    VentilationId VentilationId,
    H5057SystemKind SystemKind,
    H5057ConditioningKind Conditioning,
    MonthlyValues<AirChangeRatePerHour> HeatingAirChangeRates,
    MonthlyValues<AirChangeRatePerHour> CoolingAirChangeRates,
    MonthlyValues<EnergyKWh> FanFinalEnergyHeating,
    MonthlyValues<EnergyKWh> FanFinalEnergyCooling,
    MonthlyValues<EnergyKWh> UsefulHeatingConditioning,
    MonthlyValues<EnergyKWh> UsefulCoolingConditioning,
    MonthlyValues<EnergyKWh> UsefulHumidification,
    MonthlyValues<EnergyKWh> AirHeatingDemandCorrection,
    bool SourceInputsClosed,
    string CoverageNote)
{
    /// <summary>H 5057-1 section 8.2 useful energy associated with hygienic air renewal (LE).</summary>
    public MonthlyValues<EnergyKWh> UsefulHeatingAirRenewal { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh> UsefulCoolingAirRenewal { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    /// <summary>Quantity-specific closure for the residential heating-fan route; null denotes inherited non-residential route.</summary>
    public bool? ResidentialHeatingFanSourceClosed { get; init; }
    public bool ResidentialAnnualFanCalculated { get; init; }
    /// <summary>Scoped equation evidence from a fresh synchronized CAV
    /// calculation and independent owner reconciliation. Does not establish
    /// hypothetical equipment selection or statutory scenario admission.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool SynchronizedTreatmentEquationsVerified { get; internal init; }
    public IReadOnlyList<H5057MonthlyFanReceipt> MonthlyFanReceipts { get; init; } = Array.Empty<H5057MonthlyFanReceipt>();
    public IReadOnlyList<H5057SiteCharacteristicReceipt> SiteCharacteristicCandidates { get; init; } = Array.Empty<H5057SiteCharacteristicReceipt>();
    public IReadOnlyList<H5057ProcessBoundaryDiagnostic.KvsTemperatureReceipt?> KvsTemperatureReceipts { get; init; } = Array.Empty<H5057ProcessBoundaryDiagnostic.KvsTemperatureReceipt?>();
    public IReadOnlyList<H5057CoolingCharacteristicReceipt?> CoolingCharacteristicReceipts { get; init; } = Array.Empty<H5057CoolingCharacteristicReceipt?>();
    public double EffectiveAirVolumeCubicMetres { get; init; }
    public IReadOnlyList<double> HeatingOperatingVolumeFlowCubicMetresPerHour { get; init; } = new double[12];
    public IReadOnlyList<double> DailyRltRuntimeHours { get; init; } = new double[12];
    public IReadOnlyList<double> MonthlyUsageDays { get; init; } = new double[12];
}


public sealed record H5057RltResult(
    IReadOnlyList<H5057ZoneResult> Zones,
    IReadOnlyList<NonResidentialRltAirChangeTransfer> AirChangeTransfers,
    IReadOnlyList<Diagnostic> Diagnostics,
    bool SourceSurfaceClosed,
    bool H5057_2NumericallyAccepted)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<H5057CommonFanSettlement.Candidate>? SharedFanCandidates { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<H5057CommonAirTreatmentSettlement.Candidate>? SharedTreatmentCandidates { get; init; }
    public bool IsCalculated => Diagnostics.All(x => x.Severity != DiagnosticSeverity.Error);
    public string ExecutionProfileId { get; init; } = H5057ExecutionProfiles.ReconciledProduction.ProfileId;
    public IReadOnlyList<H5057ZoneOperatingPeriodResult> OperatingPeriods { get; init; } = Array.Empty<H5057ZoneOperatingPeriodResult>();
    public MonthlyValues<EnergyKWh> FanFinalEnergyHeating => Sum(Zones.Select(x => x.FanFinalEnergyHeating));
    public MonthlyValues<EnergyKWh> FanFinalEnergyCooling => Sum(Zones.Select(x => x.FanFinalEnergyCooling));
    public MonthlyValues<EnergyKWh> UsefulHeatingAirRenewal => Sum(Zones.Select(x => x.UsefulHeatingAirRenewal));
    public MonthlyValues<EnergyKWh> UsefulCoolingAirRenewal => Sum(Zones.Select(x => x.UsefulCoolingAirRenewal));
    public MonthlyValues<EnergyKWh> UsefulHeatingConditioning => Sum(Zones.Select(x => x.UsefulHeatingConditioning));
    public MonthlyValues<EnergyKWh> UsefulCoolingConditioning => Sum(Zones.Select(x => x.UsefulCoolingConditioning));
    public MonthlyValues<EnergyKWh> UsefulHumidification => Sum(Zones.Select(x => x.UsefulHumidification));

    private static MonthlyValues<EnergyKWh> Sum(IEnumerable<MonthlyValues<EnergyKWh>> vectors)
    {
        var values = new double[12];
        foreach (var vector in vectors)
            for (var i = 0; i < 12; i++) values[i] += vector[i];
        return new MonthlyValues<EnergyKWh>(values);
    }
}
