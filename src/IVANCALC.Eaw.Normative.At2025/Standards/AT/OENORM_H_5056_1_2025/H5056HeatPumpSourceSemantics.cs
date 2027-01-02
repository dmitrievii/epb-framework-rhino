using IVANCALC.Eaw.Core.TechnicalSystems;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>
/// Construction-period columns of H 5056-1:2025 Table 41.  A period is an engineering input;
/// the H 5056-2 wording "ab 2005" is not an exact Table-41 period and must not be silently mapped.
/// </summary>
public enum H5056HeatPumpConstructionPeriod
{
    UpTo1978,
    From1979To1994,
    From1995To2004,
    From2005To2016,
    From2017To2022,
    From2023To2024,
    From2025,
}

/// <summary>Typed source/sink rows used by the Table-41/Table-43/Table-45 heat-pump route.</summary>
public enum H5056HeatPumpSourceSinkFamily
{
    OutdoorAirToWater,
    GroundwaterOrSurfaceWaterToWater,
    GroundBrineToWater,
    WastewaterWaterOrBrineToWater,
    GroundDirectExchangeToWater,
    IndoorOrExhaustAirToDhw,
}

public enum H5056HeatPumpTechnologyState
{
    ImplementedSourceRoute,
    RegisteredFailClosed,
}

public sealed record H5056HeatPumpTechnologyContract(
    H5056HeatPumpSourceSinkFamily Family,
    H5056HeatPumpTechnologyState State,
    bool Table41Available,
    bool Table43CapacityImplemented,
    bool Table45SourceTemperatureImplemented,
    string ErrorCode,
    string Note);

/// <summary>
/// Phase 5.4 technology matrix.  Unsupported source families are represented explicitly and fail
/// closed rather than falling through the water/water or air/water equations.
/// </summary>
public static class H5056HeatPumpTechnologyRegistry
{
    public const string UnsupportedTechnologyError = "EAW-H5056-HP-TECHNOLOGY";

    public static IReadOnlyList<H5056HeatPumpTechnologyContract> All { get; } = new[]
    {
        new H5056HeatPumpTechnologyContract(H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,
            H5056HeatPumpTechnologyState.ImplementedSourceRoute, true, true, true, "",
            "Table 41 row + Table 43 air/water capacity + Table 45 interval outdoor-air source temperature."),
        new H5056HeatPumpTechnologyContract(H5056HeatPumpSourceSinkFamily.GroundwaterOrSurfaceWaterToWater,
            H5056HeatPumpTechnologyState.ImplementedSourceRoute, true, true, true, "",
            "Table 41 row + Table 43 water/water capacity + Table 45 +10 °C groundwater source temperature."),
        new H5056HeatPumpTechnologyContract(H5056HeatPumpSourceSinkFamily.GroundBrineToWater,
            H5056HeatPumpTechnologyState.RegisteredFailClosed, true, false, false, UnsupportedTechnologyError,
            "Table 41 is transcribed, but the complete Table 43/45 brine route is not integrated in Phase 5.4."),
        new H5056HeatPumpTechnologyContract(H5056HeatPumpSourceSinkFamily.WastewaterWaterOrBrineToWater,
            H5056HeatPumpTechnologyState.RegisteredFailClosed, true, false, false, UnsupportedTechnologyError,
            "Table 41 is transcribed; the complete wastewater Table 42/43/45 route is not integrated in Phase 5.4."),
        new H5056HeatPumpTechnologyContract(H5056HeatPumpSourceSinkFamily.GroundDirectExchangeToWater,
            H5056HeatPumpTechnologyState.RegisteredFailClosed, true, false, false, UnsupportedTechnologyError,
            "Table 41 is transcribed, but the complete direct-exchange Table 43/45 route is not integrated in Phase 5.4."),
        new H5056HeatPumpTechnologyContract(H5056HeatPumpSourceSinkFamily.IndoorOrExhaustAirToDhw,
            H5056HeatPumpTechnologyState.RegisteredFailClosed, true, false, false, UnsupportedTechnologyError,
            "Table 41 row is transcribed; §9.5 compact-DHW topology is registered fail-closed pending a complete route."),
    };

    public static H5056HeatPumpTechnologyContract Resolve(H5056HeatPumpSourceSinkFamily family) =>
        All.Single(x => x.Family == family);

    public static void EnsureExecutable(H5056HeatPumpSourceSinkFamily family)
    {
        var row = Resolve(family);
        if (row.State == H5056HeatPumpTechnologyState.ImplementedSourceRoute) return;
        throw new InvalidOperationException($"{UnsupportedTechnologyError}: heat-pump source/sink family '{family}' is registered but its complete Table 43/45 production route is not implemented. No fallback to air/water or water/water equations is permitted.");
    }
}

/// <summary>H 5056-1:2025 Table 41 thermodynamic-quality defaults.</summary>
public static class H5056HeatPumpTable41
{
    public static H5056HeatPumpConstructionPeriod PeriodFromConstructionYear(int year) => year switch
    {
        <= 0 or > 2100 => throw new ArgumentOutOfRangeException(nameof(year), "Actual construction year is required."),
        <= 1978 => H5056HeatPumpConstructionPeriod.UpTo1978,
        <= 1994 => H5056HeatPumpConstructionPeriod.From1979To1994,
        <= 2004 => H5056HeatPumpConstructionPeriod.From1995To2004,
        <= 2016 => H5056HeatPumpConstructionPeriod.From2005To2016,
        <= 2022 => H5056HeatPumpConstructionPeriod.From2017To2022,
        <= 2024 => H5056HeatPumpConstructionPeriod.From2023To2024,
        _ => H5056HeatPumpConstructionPeriod.From2025,
    };

    public static double DefaultThermodynamicQualityFactor(
        H5056HeatPumpSourceSinkFamily family,
        H5056HeatPumpConstructionPeriod period)
    {
        var index = period switch
        {
            H5056HeatPumpConstructionPeriod.From2025 => 0,
            H5056HeatPumpConstructionPeriod.From2023To2024 => 1,
            H5056HeatPumpConstructionPeriod.From2017To2022 => 2,
            H5056HeatPumpConstructionPeriod.From2005To2016 => 3,
            H5056HeatPumpConstructionPeriod.From1995To2004 => 4,
            H5056HeatPumpConstructionPeriod.From1979To1994 => 5,
            H5056HeatPumpConstructionPeriod.UpTo1978 => 6,
            _ => throw new ArgumentOutOfRangeException(nameof(period), period, null),
        };

        var row = family switch
        {
            H5056HeatPumpSourceSinkFamily.OutdoorAirToWater => new[] { 0.42, 0.38, 0.36, 0.30, 0.27, 0.24, 0.22 },
            H5056HeatPumpSourceSinkFamily.GroundwaterOrSurfaceWaterToWater => new[] { 0.46, 0.43, 0.43, 0.40, 0.36, 0.32, 0.29 },
            H5056HeatPumpSourceSinkFamily.GroundBrineToWater => new[] { 0.51, 0.50, 0.50, 0.44, 0.40, 0.36, 0.31 },
            H5056HeatPumpSourceSinkFamily.WastewaterWaterOrBrineToWater => new[] { 0.51, 0.50, 0.50, 0.44, 0.40, 0.36, 0.31 },
            H5056HeatPumpSourceSinkFamily.GroundDirectExchangeToWater => new[] { 0.47, 0.46, 0.46, 0.44, 0.40, 0.36, 0.31 },
            H5056HeatPumpSourceSinkFamily.IndoorOrExhaustAirToDhw => new[] { 0.33, 0.33, 0.30, 0.26, 0.24, 0.22, 0.18 },
            _ => throw new ArgumentOutOfRangeException(nameof(family), family, null),
        };
        return row[index];
    }

    public static H5056HeatPumpSourceSinkFamily FamilyForPreset(H5056HeatingDhwPreset preset) => preset switch
    {
        H5056HeatingDhwPreset.EfhGroundwaterHeatPump => H5056HeatPumpSourceSinkFamily.GroundwaterOrSurfaceWaterToWater,
        H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler => H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,
        _ => throw new ArgumentOutOfRangeException(nameof(preset), preset, "No Table-41 electrical heat-pump family is registered for this preset."),
    };
}

/// <summary>Source-exact Table 43 capacity rows currently integrated in the production calculator.</summary>
public static class H5056HeatPumpTable43
{
    public static double ThermalCapacityKilowatts(
        H5056HeatPumpSourceSinkFamily family,
        double nominalPowerKilowatts,
        double sinkTemperatureCelsius,
        double sourceTemperatureCelsius)
    {
        if (!(nominalPowerKilowatts > 0.0) || !double.IsFinite(nominalPowerKilowatts))
            throw new ArgumentOutOfRangeException(nameof(nominalPowerKilowatts));
        H5056HeatPumpTechnologyRegistry.EnsureExecutable(family);

        return H5056HeatPumpIntervalEquations.Table43CapacityKilowatts(family,
            nominalPowerKilowatts, sinkTemperatureCelsius, sourceTemperatureCelsius);
    }
}

/// <summary>Typed subset of H 5056-1:2025 Table 45 used by the integrated production routes.</summary>
public static class H5056HeatPumpTable45
{
    public static double SourceTemperatureCelsius(H5056HeatPumpSourceSinkFamily family, double outdoorIntervalTemperatureCelsius)
    {
        H5056HeatPumpTechnologyRegistry.EnsureExecutable(family);
        return family switch
        {
            H5056HeatPumpSourceSinkFamily.OutdoorAirToWater => outdoorIntervalTemperatureCelsius,
            H5056HeatPumpSourceSinkFamily.GroundwaterOrSurfaceWaterToWater => 10.0,
            _ => throw new InvalidOperationException($"{H5056HeatPumpTechnologyRegistry.UnsupportedTechnologyError}: no integrated Table-45 source-temperature equation for {family}."),
        };
    }
}

public enum H5056HeatPumpRuntimePolicy
{
    SourceExactNonModulating,
    ReconciledModulatingAvailableDuration,
}

public sealed record H5056HeatPumpRuntimeState(
    double LoadFactor,
    double ModulationDegree,
    double ModulationFactor,
    double RuntimeHours,
    bool SourceClosed,
    string ProfileId);

/// <summary>
/// Eq. (129)-(131)/(138) runtime gate.  It never clips an overload to FC=1.  For the printed
/// modulating-equipment algebra, equality with the available duration is retained only as an explicit
/// named reconciliation because Eq. (130)/(138) and the strict runtime prose are not mutually closed.
/// </summary>
public static class H5056HeatPumpRuntimeCalculator
{
    public const string RuntimeCapacityError = "EAW-H5056-HP-RUNTIME-139";
    public const string ModulatingDurationReconciliationProfile = "AT2025-H5056-HP-MODULATING-AVAILABLE-DURATION-RECONCILIATION-v1";
    private const double Tolerance = 1e-10;
    public const string SharedRuntimeProfile = "AT2025-H5056-HP-JOINT-INTERVAL-CAPACITY-RECONCILIATION-v1";
    public const string SharedCapacityError = "EAW-H5056-HP-SHARED-CAPACITY-001";

    /// <summary>
    /// One compressor, two sequential service temperatures: RH and DHW share the
    /// actual interval capacity and may not each consume the entire interval.
    /// This is a named conservative §9.3 reconciliation, not source-certified H5056-2.
    /// </summary>
    public static (H5056HeatPumpRuntimeState? Heating,
        H5056HeatPumpRuntimeState? Dhw, double CommonLoadFactor, double TotalRuntimeHours)
        ResolveJoint(double heatingKilowattHours, double heatingPowerKilowatts,
            double heatingHours, double dhwKilowattHours, double dhwPowerKilowatts,
            double intervalHours, H5056HeatPumpRuntimePolicy policy)
    {
        if (!Enum.IsDefined(policy)) throw new ArgumentOutOfRangeException(nameof(policy));
        if (!(intervalHours > 0.0) || !double.IsFinite(intervalHours))
            throw new InvalidOperationException($"{SharedCapacityError}: interval hours must be finite and positive.");
        if (!double.IsFinite(heatingKilowattHours) || heatingKilowattHours < 0 ||
            !double.IsFinite(dhwKilowattHours) || dhwKilowattHours < 0)
            throw new InvalidOperationException($"{SharedCapacityError}: service demands must be finite and nonnegative.");
        var heating = heatingKilowattHours > 0
            ? Resolve(heatingKilowattHours, heatingPowerKilowatts, heatingHours, policy) : null;
        var dhw = dhwKilowattHours > 0
            ? Resolve(dhwKilowattHours, dhwPowerKilowatts, intervalHours, policy) : null;
        // The separate calls above retain the individual service capacity
        // checks. Modulating services sharing a compressor must then use one
        // common degree, rather than each independently occupying the calendar.
        if (policy == H5056HeatPumpRuntimePolicy.ReconciledModulatingAvailableDuration)
        {
            var hFull = heatingKilowattHours > 0 ? heatingKilowattHours / heatingPowerKilowatts : 0;
            var wFull = dhwKilowattHours > 0 ? dhwKilowattHours / dhwPowerKilowatts : 0;
            if (hFull+wFull>intervalHours+1e-9)
                throw new H5056HeatPumpCapacityException($"{SharedCapacityError}: combined full-power duty exceeds the compressor interval.");
            var common = ResolveSharedFullPowerHours(hFull, wFull, intervalHours, policy,
                heating is null ? null : heatingHours);
            if (heating is not null)
            {
                if (common.HeatingHours > heatingHours + Tolerance)
                    throw new H5056HeatPumpCapacityException($"{SharedCapacityError}: common modulation exceeds the heating service calendar.");
                heating = heating with { RuntimeHours = common.HeatingHours,
                    LoadFactor = common.HeatingHours / heatingHours,
                    ModulationDegree = common.Degree, ModulationFactor = common.Factor };
            }
            if (dhw is not null)
                dhw = dhw with { RuntimeHours = common.DhwHours,
                    LoadFactor = common.DhwHours / intervalHours,
                    ModulationDegree = common.Degree, ModulationFactor = common.Factor };
        }
        var total = (heating?.RuntimeHours ?? 0.0) + (dhw?.RuntimeHours ?? 0.0);
        if (total > intervalHours + 1e-9)
            throw new H5056HeatPumpCapacityException($"{SharedCapacityError}: one compressor needs {total:R} hours for RH+DHW in a {intervalHours:R}-hour interval. The energy balance cannot discard an overload.");
        return (heating, dhw, Math.Clamp(total / intervalHours, 0.0, 1.0), total);
    }

    // One normalized full-power time basis for the graph-owned physical
    // compressor and the combined-service interval operator. The existing
    // shared-calendar tolerance and explicitly comparative modulation policy
    // are retained; this does not promote §9.3 to source closure.
    internal static (double HeatingHours,double DhwHours,double Degree,double Factor)
        ResolveSharedFullPowerHours(double heatingFullPowerHours,double dhwFullPowerHours,
            double calendarHours,H5056HeatPumpRuntimePolicy policy,double? heatingCalendarHours=null)
    {
        if(!double.IsFinite(calendarHours)||calendarHours<=0||!Enum.IsDefined(policy))
            throw new InvalidOperationException("REF7N invalid shared compressor interval.");
        EawGeneratorDispatch.RequireCalendar(calendarHours,1e-9,heatingFullPowerHours,dhwFullPowerHours);
        if(policy==H5056HeatPumpRuntimePolicy.SourceExactNonModulating)
            return (heatingFullPowerHours,dhwFullPowerHours,1,1);
        var state=Resolve(heatingFullPowerHours+dhwFullPowerHours,1,calendarHours,policy);
        // The admissible common degree must meet BOTH calendar constraints.
        // Reuse Eq129-139's existing degree function at the heating subcalendar
        // rather than fail a physically feasible short-duty heating service.
        // The tighter of the two capacity-derived degrees governs both sinks.
        if(heatingCalendarHours is double heatingLimit && heatingFullPowerHours>0)
        {
            var heatingState=Resolve(heatingFullPowerHours,1,heatingLimit,policy);
            if(heatingState.ModulationDegree>state.ModulationDegree)
                state=heatingState;
        }
        var rh=heatingFullPowerHours/state.ModulationDegree;
        var rw=dhwFullPowerHours/state.ModulationDegree;
        EawGeneratorDispatch.RequireCalendar(calendarHours,1e-9,rh,rw);
        return (rh,rw,state.ModulationDegree,state.ModulationFactor);
    }

    public static H5056HeatPumpRuntimeState Resolve(
        double intervalHeatKilowattHours,
        double intervalThermalPowerKilowatts,
        double availableHours,
        H5056HeatPumpRuntimePolicy policy)
    {
        if (!double.IsFinite(intervalHeatKilowattHours) || intervalHeatKilowattHours < 0.0)
            throw new InvalidOperationException($"{RuntimeCapacityError}: interval demand must be finite and nonnegative.");
        if (!Enum.IsDefined(policy)) throw new ArgumentOutOfRangeException(nameof(policy));
        if (intervalHeatKilowattHours == 0.0)
            return new H5056HeatPumpRuntimeState(0.0, 1.0, 1.0, 0.0,
                policy == H5056HeatPumpRuntimePolicy.SourceExactNonModulating,
                policy == H5056HeatPumpRuntimePolicy.SourceExactNonModulating ? "H5056-1-EQ129-139-SOURCE-EXACT" : ModulatingDurationReconciliationProfile);
        if (!(intervalThermalPowerKilowatts > 0.0) || !(availableHours > 0.0) ||
            !double.IsFinite(intervalThermalPowerKilowatts) || !double.IsFinite(availableHours))
            throw new InvalidOperationException($"{RuntimeCapacityError}: operating state is undefined for Q={intervalHeatKilowattHours:R}, P={intervalThermalPowerKilowatts:R}, h={availableHours:R}.");

        var reconciledModulating = policy == H5056HeatPumpRuntimePolicy.ReconciledModulatingAvailableDuration;
        var rawModulationDegree = reconciledModulating
            ? intervalHeatKilowattHours / (intervalThermalPowerKilowatts * availableHours)
            : 1.0;
        var modulationDegree = reconciledModulating ? Math.Clamp(rawModulationDegree, 0.50, 1.0) : 1.0;
        var runtimeHours = intervalHeatKilowattHours / (intervalThermalPowerKilowatts * modulationDegree);

        // The standard states t_H,WP,in must be smaller than t_in.  The modulating Eq.(130)/(138)
        // reconciliation can algebraically give equality; equality is therefore allowed only inside
        // that named, non-source-closed reconciliation.  True overload is rejected in both policies.
        var infeasible = reconciledModulating
            ? runtimeHours > availableHours + Tolerance
            : runtimeHours >= availableHours - Tolerance;
        if (infeasible)
            throw new H5056HeatPumpCapacityException($"{RuntimeCapacityError}: required runtime {runtimeHours:R} h exceeds the admitted Phase-5.4 runtime boundary for available duration {availableHours:R} h (Q={intervalHeatKilowattHours:R} kWh, P={intervalThermalPowerKilowatts:R} kW, policy={policy}). No FC clipping or energy disappearance is permitted.");

        var loadFactor = runtimeHours / availableHours;
        var modulationFactor = reconciledModulating ? ModulationFactorFromDegree(modulationDegree) : 1.0;
        return new H5056HeatPumpRuntimeState(loadFactor, modulationDegree, modulationFactor, runtimeHours,
            SourceClosed: !reconciledModulating,
            ProfileId: reconciledModulating ? ModulatingDurationReconciliationProfile : "H5056-1-EQ129-139-SOURCE-EXACT");
    }

    private static double ModulationFactorFromDegree(double modulationDegree)
    {
        const double minimumModulationDegree = 0.50;
        const double maximumModulationFactor = 1.10;
        var mg = Math.Clamp(modulationDegree, minimumModulationDegree, 1.0);
        return 1.0 + (mg - 1.0) * (maximumModulationFactor - 1.0) / (minimumModulationDegree - 1.0);
    }
}

internal sealed class H5056HeatPumpCapacityException(string message) : InvalidOperationException(message);

public enum H5056HeatPumpSemanticState
{
    SourceExactProduction,
    NamedReconciliation,
    BlockedSourceGap,
    ValidationEvidenceOnly,
    RegisteredFailClosed,
}

public sealed record H5056HeatPumpFinding(
    string FindingId,
    string Topic,
    H5056HeatPumpSemanticState State,
    bool ProductionExecutionAllowed,
    bool SourceSemanticsClosed,
    string ErrorCode,
    string ProductionPolicy,
    string AuthorQuestionId);

/// <summary>Phase 5.4 heat-pump source semantics; target residuals never select a policy.</summary>
public static class H5056HeatPumpSourceSemantics
{
    public const string CombinedRuntimeError = "EAW-H5056-HP-COMBINED-145";
    public const string Table33TemperatureError = "EAW-H5056-WS-033";
    public const string ModulatingDurationError = "EAW-H5056-HP-MOD-130-138";
    public const string BivalenceBoundaryError = "EAW-H5056-HP-BIV-BOUNDARY";
    public const string Table41YearError = "EAW-H5056-HP-T41-YEAR";
    public const string CombinedSeparateServiceEvidenceProfile = "AT2025-H5056-HP-COMBINED-SEPARATE-SERVICE-EVIDENCE-v1";
    public const string BivalenceHpInclusiveBoundaryProfile = "AT2025-H5056-HP-BIVALENCE-HP-INCLUSIVE-BOUNDARY-RECONCILIATION-v1";
    public const string Part2Ab2005ValidationPeriodProfile = "AT2025-H5056-HP-PART2-AB2005-AS-2005-2016-VALIDATION-EVIDENCE-v1";

    public static H5056HeatPumpFinding Table33CombinedStorageTemperature { get; } = new(
        "AUD-H5056-012", "Table 33 does not define an unambiguous heating-storage temperature for the Table-47 combined HP/DHW topology.",
        H5056HeatPumpSemanticState.BlockedSourceGap, false, false, Table33TemperatureError,
        "Retain the Phase-5.2 EAW-H5056-WS-033 blocker; no inferred storage temperature is permitted.", "NAQ-H5056-010");

    public static H5056HeatPumpFinding ModulatingRuntimeSemantics { get; } = new(
        "AUD-H5056-013", "Eq. (130)/(138) modulating runtime algebra conflicts with the strict t_H,WP,in < t_in prose.",
        H5056HeatPumpSemanticState.NamedReconciliation, true, false, ModulatingDurationError,
        $"Only {H5056HeatPumpRuntimeCalculator.ModulatingDurationReconciliationProfile} may execute; overload remains a hard error.", "NAQ-H5056-011");

    public static H5056HeatPumpFinding CombinedRuntime { get; } = new(
        "AUD-H5056-014", "Combined RH/DHW heat-pump operation requires summed interval runtimes, but the common denominator/part-load algorithm is not specified.",
        H5056HeatPumpSemanticState.BlockedSourceGap, false, false, CombinedRuntimeError,
        $"Generic production is blocked. The former separate-service route is retained only under explicit validation evidence profile {CombinedSeparateServiceEvidenceProfile}.", "NAQ-H5056-012");

    public static H5056HeatPumpFinding RuntimeOverload { get; } = new(
        "AUD-H5056-015", "Interval overload was silently clipped to FC=1.",
        H5056HeatPumpSemanticState.SourceExactProduction, true, true, H5056HeatPumpRuntimeCalculator.RuntimeCapacityError,
        "Required runtime is checked explicitly against available duration; infeasible intervals throw and no energy is discarded.", "");

    public static H5056HeatPumpFinding AlternativeBivalenceBoundary { get; } = new(
        "AUD-H5056-016", "Printed Eq. (148)/(151) both include the exact bivalence-point class.",
        H5056HeatPumpSemanticState.NamedReconciliation, true, false, BivalenceBoundaryError,
        $"The exact bivalence class is assigned once to the heat pump under {BivalenceHpInclusiveBoundaryProfile}; no target residual chooses the boundary.", "NAQ-H5056-013");

    public static H5056HeatPumpFinding Table41ConstructionPeriod { get; } = new(
        "AUD-H5056-017", "H 5056-2 'Baujahr ab 2005' does not identify one H 5056-1 Table-41 column.",
        H5056HeatPumpSemanticState.ValidationEvidenceOnly, true, false, Table41YearError,
        $"Exact project construction period selects Table 41. The historical 2005-2016 value is retained only as {Part2Ab2005ValidationPeriodProfile} when no exact year is supplied.", "NAQ-H5056-014");

    public static H5056HeatPumpFinding TechnologyCoverage { get; } = new(
        "AUD-H5056-018", "§9 coverage previously overclaimed absent brine/water, DX/water and compact-DHW routes.",
        H5056HeatPumpSemanticState.RegisteredFailClosed, true, true, H5056HeatPumpTechnologyRegistry.UnsupportedTechnologyError,
        "Coverage is split by source/sink family. Unsupported families are typed and fail closed rather than falling through another family.", "");

    public static H5056HeatPumpFinding ParallelBranch { get; } = new(
        "PH50-H5056-002", "Bivalent-parallel Eq. (152)-(159) had no production calculation route.",
        H5056HeatPumpSemanticState.SourceExactProduction, true, true, "",
        "A dedicated typed HGT allocation calculator now executes Eq. (152)-(159); end-to-end equipment/carrier certification remains separate.", "");

    public static H5056HeatPumpFinding GasAbsorptionBoundary { get; } = new(
        "AUD-H5056-B11-GAS", "Section 8.5.4 eAWZ and environmental heat must be reconciled with Eq.14-16; definition 3.18 specifies a differently named fEAZ.",
        H5056HeatPumpSemanticState.ValidationEvidenceOnly, true, false, "EAW-H5056-HP-GAS-EAWZ",
        "Inherited numerical route remains executable but not source-closed; no alternate carrier factor admitted.", "NAQ-H5056-B11-GAS");

    public static H5056HeatPumpFinding GroundwaterAuxiliaryCopBoundary { get; } = new(
        "AUD-H5056-B11-AUX", "Table58 excludes auxiliary power already included in COP measurement; fixture does not declare this split.",
        H5056HeatPumpSemanticState.ValidationEvidenceOnly, true, false, "EAW-H5056-HP-AUX-COP",
        "Standard Table58 factor used at Table42 nominal point and actual Eq137 runtime; COP measurement boundary remains open.", "NAQ-H5056-B11-AUX");

    public static H5056HeatPumpFinding GroundwaterHydronicRuntime { get; } = new(
        "AUD-H5056-B11B-RUNTIME", "Eq.243 (2019/2024 Eq.178) names boiler runtime; no heat-pump hydronic runtime substitution is established.",
        H5056HeatPumpSemanticState.ValidationEvidenceOnly, true, false, "EAW-H5056-HP-HYDRONIC-RUNTIME",
        "Inherited Eq.76 building design-power equivalent hours remain numerical evidence only. Distinguish compressor, source pump and distribution pump durations; no residual-derived schedule admitted.", "NAQ-H5056-B11B-RUNTIME");

    public static H5056HeatPumpFinding GroundwaterClimateIntervalBoundary { get; } = new(
        "AUD-H5056-B11B-CLIMATE", "Section 9.1 hourly frequency, Eq.133 daily degree-days and Eq.134 integer classes require distinct temporal contracts.",
        H5056HeatPumpSemanticState.ValidationEvidenceOnly, true, false, "EAW-H5056-HP-CLIMATE-BOUNDARY",
        "Annex C arithmetic checked separately; RK/site amplitude selection, class rounding, and any fractional day membership are not admitted by arithmetic closure alone.", "NAQ-H5056-B11B-CLIMATE");

    public static IReadOnlyList<H5056HeatPumpFinding> All { get; } = new[]
    {
        GasAbsorptionBoundary, GroundwaterAuxiliaryCopBoundary, GroundwaterHydronicRuntime, GroundwaterClimateIntervalBoundary, Table33CombinedStorageTemperature, ModulatingRuntimeSemantics, CombinedRuntime, RuntimeOverload,
        AlternativeBivalenceBoundary, Table41ConstructionPeriod, TechnologyCoverage, ParallelBranch,
    };

    public static IReadOnlyList<H5056HeatPumpFinding> ForPreset(H5056HeatingDhwPreset preset) => preset switch
    {
        H5056HeatingDhwPreset.MfhGasHeatPump => new[] { GasAbsorptionBoundary },
        H5056HeatingDhwPreset.EfhGroundwaterHeatPump => new[] { RuntimeOverload, Table41ConstructionPeriod, TechnologyCoverage, GroundwaterAuxiliaryCopBoundary, GroundwaterHydronicRuntime, GroundwaterClimateIntervalBoundary },
        H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler => new[]
        {
            Table33CombinedStorageTemperature, ModulatingRuntimeSemantics, CombinedRuntime, RuntimeOverload,
            AlternativeBivalenceBoundary, Table41ConstructionPeriod, TechnologyCoverage,
        },
        _ => Array.Empty<H5056HeatPumpFinding>(),
    };

    public static bool ProductionExecutionAllowedForPreset(H5056HeatingDhwPreset preset) =>
        ForPreset(preset).All(x => x.ProductionExecutionAllowed);

    public static void EnsureProductionExecutionAllowed(H5056HeatingDhwPreset preset, bool validationOnlyContext)
    {
        if (validationOnlyContext) return;
        var blockers = ForPreset(preset).Where(x => !x.ProductionExecutionAllowed).ToArray();
        if (blockers.Length == 0) return;
        throw new H5056SourceUnavailableException($"EAW-H5056-PH54-BLOCKED: preset '{preset}' is not eligible for generic production while {string.Join(", ", blockers.Select(x => x.FindingId + "/" + x.ErrorCode))} remain unresolved. Validation-only replay may exercise explicitly identified evidence policies, but cannot certify source closure.");
    }

    public static bool SourceSemanticsClosedForPreset(H5056HeatingDhwPreset preset) =>
        ForPreset(preset).All(x => x.SourceSemanticsClosed);

    public static IReadOnlyList<string> OpenFindingIdsForPreset(H5056HeatingDhwPreset preset) =>
        ForPreset(preset).Where(x => !x.SourceSemanticsClosed).Select(x => x.FindingId).Distinct(StringComparer.Ordinal).ToArray();

    public static string EnsureCombinedOperationAllowed(double requiredHeating, double requiredDhw, bool validationOnlyContext)
    {
        if (requiredHeating <= 0.0 || requiredDhw <= 0.0) return "H5056-1-SINGLE-SERVICE";
        if (validationOnlyContext) return CombinedSeparateServiceEvidenceProfile;
        throw new InvalidOperationException($"{CombinedRuntimeError}: combined RH/DHW interval operation requires a shared runtime/part-load state after Eq. (145), but H 5056-1 does not define the common duration denominator. Generic production is blocked; separate RH/DHW operating states are validation evidence only.");
    }

    public static (double Factor, bool SourceClosed, string Profile) ResolveTable41Factor(
        H5056HeatingDhwPreset preset,
        H5056HeatPumpConstructionPeriod? exactPeriod)
    {
        var family = H5056HeatPumpTable41.FamilyForPreset(preset);
        if (exactPeriod is { } period)
            return (H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(family, period), true, $"H5056-1-TABLE41-{period}");

        // This is not a production-source claim: Part 2 says only "ab 2005".  Preserve the old
        // deterministic value solely as identified validation/reconciliation evidence.
        return (H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(family, H5056HeatPumpConstructionPeriod.From2005To2016),
            false, Part2Ab2005ValidationPeriodProfile);
    }
}

public sealed record H5056BivalentAlternativeAllocation(
    double TotalHeatingDegreeDays,
    double HeatPumpHeatingDegreeDays,
    double AdditionalGeneratorHeatingDegreeDays,
    double HeatPumpShare,
    double AdditionalGeneratorShare,
    string ProfileId,
    bool SourceClosed);

/// <summary>
/// Named reconciliation for §9.4.1 exact-bivalence overlap: the exact θBp class belongs once to the HP,
/// and only classes strictly below θBp belong to the additional generator.
/// </summary>
public static class H5056BivalentAlternativeHeatAllocationCalculator
{
    public static H5056BivalentAlternativeAllocation Calculate(
        IReadOnlyDictionary<int, double> heatingDayCounts,
        double indoorTemperatureCelsius,
        double bivalenceTemperatureCelsius)
        => Calculate(heatingDayCounts, indoorTemperatureCelsius, bivalenceTemperatureCelsius, null);

    // Eq.149–151: use the same explicitly resolved control for the share,
    // service allocation and trace. The legacy inclusive profile is retained
    // when no graph control is supplied.
    public static H5056BivalentAlternativeAllocation Calculate(
        IReadOnlyDictionary<int, double> heatingDayCounts,
        double indoorTemperatureCelsius,
        double bivalenceTemperatureCelsius,
        Func<int,bool>? primaryOwns)
    {
        H5056HeatPumpIntervalEquations.ValidateHeatingClasses(heatingDayCounts, indoorTemperatureCelsius, bivalenceTemperatureCelsius);
        var total = 0.0;
        var hp = 0.0;
        foreach (var (temperature, daysRaw) in heatingDayCounts)
        {
            var days = daysRaw;
            var hgt = Math.Max(0.0, indoorTemperatureCelsius - temperature) * days;
            total += hgt;
            if (primaryOwns?.Invoke(temperature) ?? temperature >= bivalenceTemperatureCelsius) hp += hgt;
        }
        var additional = Math.Max(0.0, total - hp);
        return new H5056BivalentAlternativeAllocation(
            total, hp, additional,
            total <= 1e-12 ? 0.0 : hp / total,
            total <= 1e-12 ? 0.0 : additional / total,
            primaryOwns is null ? H5056HeatPumpSourceSemantics.BivalenceHpInclusiveBoundaryProfile
                : "AT2025-H5056-HP-BIVALENCE-GRAPH-CLASS-OWNER-v1",
            SourceClosed: false);
    }
}

public sealed record H5056BivalentParallelTemperatureClass(
    int TemperatureCelsius,
    double HeatingDays,
    double TotalHeatingDegreeDays,
    double HeatPumpHeatingDegreeDays,
    double AdditionalGeneratorHeatingDegreeDays,
    double HeatPumpRequiredHeatKilowattHours,
    double AdditionalGeneratorRequiredHeatKilowattHours);

public sealed record H5056BivalentParallelAllocation(
    double TotalHeatingDegreeDays,
    double HeatPumpHeatingDegreeDays,
    double AdditionalGeneratorHeatingDegreeDays,
    double HeatingDaysAtOrBelowBivalencePoint,
    double HeatPumpShare,
    double AdditionalGeneratorShare,
    double HeatPumpRequiredHeatKilowattHours,
    double AdditionalGeneratorRequiredHeatKilowattHours,
    IReadOnlyList<H5056BivalentParallelTemperatureClass> Classes,
    bool SourceClosed,
    string Source);

/// <summary>
/// Source-exact H 5056-1:2025 §9.4.2 Eq. (152)-(159) bivalent-parallel monthly HGT allocation.
/// Below θBp the HP retains the constant (θi,h-θBp) HGT share and the additional generator supplies
/// (θBp-θe); at θBp the additional share is zero, so the class is counted exactly once.
/// </summary>
public static class H5056BivalentParallelHeatAllocationCalculator
{
    public static H5056BivalentParallelAllocation Calculate(
        double requiredHeatingKilowattHours,
        IReadOnlyDictionary<int, double> heatingDayCounts,
        double indoorTemperatureCelsius,
        double bivalenceTemperatureCelsius)
    {
        if (requiredHeatingKilowattHours < 0.0 || !double.IsFinite(requiredHeatingKilowattHours))
            throw new ArgumentOutOfRangeException(nameof(requiredHeatingKilowattHours));
        H5056HeatPumpIntervalEquations.ValidateHeatingClasses(heatingDayCounts, indoorTemperatureCelsius, bivalenceTemperatureCelsius);

        var raw = new List<(int T, double Days, double Total, double Hp, double Additional)>();
        var total = 0.0;
        var hpTotal = 0.0;
        var additionalTotal = 0.0;
        var daysBelowOrAt = 0.0;
        foreach (var (temperature, daysRaw) in heatingDayCounts.OrderBy(x => x.Key))
        {
            var days = daysRaw;
            if (days <= 0.0) continue;
            var totalHgt = Math.Max(0.0, indoorTemperatureCelsius - temperature) * days;
            if (totalHgt <= 0.0) continue;

            double additionalHgt;
            double hpHgt;
            if (temperature <= bivalenceTemperatureCelsius)
            {
                daysBelowOrAt += days; // Eq. (159)
                additionalHgt = Math.Max(0.0, bivalenceTemperatureCelsius - temperature) * days;
                hpHgt = Math.Max(0.0, indoorTemperatureCelsius - bivalenceTemperatureCelsius) * days;
            }
            else
            {
                additionalHgt = 0.0;
                hpHgt = totalHgt;
            }
            // Algebraic identity of Eq. (158): HGT_H,x,pa = HGT_H,x,al - (θi,h-θBp)*dHeiz,bp.
            if (Math.Abs((hpHgt + additionalHgt) - totalHgt) > 1e-9)
                throw new InvalidOperationException("EAW-H5056-HP-PA-158: bivalent-parallel HGT partition identity failed.");

            total += totalHgt;
            hpTotal += hpHgt;
            additionalTotal += additionalHgt;
            raw.Add((temperature, days, totalHgt, hpHgt, additionalHgt));
        }

        if (requiredHeatingKilowattHours > 0.0 && total <= 1e-12)
            throw new InvalidOperationException("EAW-H5056-HP-HGT: positive heating demand has no allocatable heating degree-days.");

        // Eq. (153): each interval weight is HGT_in,pa / HGT. Aggregating the interval HGT
        // numerators yields the monthly HP and additional-system shares used by Eq. (152)/(156).
        var hpShare = total <= 1e-12 ? 0.0 : hpTotal / total;
        var additionalShare = total <= 1e-12 ? 0.0 : additionalTotal / total;
        var classes = raw.Select(x => new H5056BivalentParallelTemperatureClass(
            x.T, x.Days, x.Total, x.Hp, x.Additional,
            requiredHeatingKilowattHours * (total <= 1e-12 ? 0.0 : x.Hp / total),
            requiredHeatingKilowattHours * (total <= 1e-12 ? 0.0 : x.Additional / total))).ToArray();

        return new H5056BivalentParallelAllocation(
            total, hpTotal, additionalTotal, daysBelowOrAt,
            hpShare, additionalShare,
            requiredHeatingKilowattHours * hpShare,
            requiredHeatingKilowattHours * additionalShare,
            classes,
            SourceClosed: true,
            Source: "H 5056-1:2025-10 §9.4.2 Eq.(152)-(159): bivalent-parallel HGT allocation; runtime follows monovalent §9.2.1 with bivalence-adjusted load factor.");
    }
}
