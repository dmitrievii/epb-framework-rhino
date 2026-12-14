namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Timebase identity, not a declaration of complete statutory admission.</summary>
public enum H5056HydronicRuntimeBasis
{
    NotInstalled, BoilerEquivalentEq79, ExchangerEquivalentEq80Candidate,
    NominalGeneratorEquivalentUnqualified, BuildingDesignEquivalentUnqualified,
    CombinedServiceDiagnostic, DeclaredDistributionOperation, CompressorAndBoilerRuntimeDiagnostic, ExchangerEq80IndependentRatingConditional, ReferenceHeatPumpIntervalDiagnostic
}

/// <summary>Circulation timebase and electricity. Hours per representative circuit;
/// power is aggregate power for parallel identical units. No compressor or storage runtime is inferred.</summary>
public sealed record H5056HydronicOperatingTimeReceipt(
    H5056HydronicRuntimeBasis Basis, double RuntimeHours, double CalendarHours,
    double PumpPowerKilowatts, double ElectricityKilowattHours)
{
    public bool ExceedsCalendar => RuntimeHours > CalendarHours + 1e-8;
}

/// <summary>Eq.23 period attribution, not an additional demand credit.</summary>
public sealed record H5056DhwPumpRecoveryBounds(double MinimumKilowattHours, double MaximumKilowattHours)
{
    public bool Exact => MinimumKilowattHours == MaximumKilowattHours;
}

public static class H5056HydronicOperatingTime
{
    internal static double EquivalentHours(double requiredHeatKilowattHours, double powerKilowatts) =>
        powerKilowatts > 0 ? H5056NormativeEquationKernel.Eq79Or107GeneratorRuntimeHours(requiredHeatKilowattHours, powerKilowatts) : 0;

    internal static H5056HydronicOperatingTimeReceipt Inherited(bool installed, double pumpPowerKilowatts,
        double heatingEquivalentHours, double combinedEquivalentHours, bool combinedDiagnostic,
        bool boiler, bool exchanger, bool ratedGenerator, double calendarHours)
    {
        if (!installed) return new(H5056HydronicRuntimeBasis.NotInstalled, 0, calendarHours, 0, 0);
        var basis = combinedDiagnostic ? H5056HydronicRuntimeBasis.CombinedServiceDiagnostic :
            !ratedGenerator ? H5056HydronicRuntimeBasis.BuildingDesignEquivalentUnqualified :
            boiler ? H5056HydronicRuntimeBasis.BoilerEquivalentEq79 :
            exchanger ? H5056HydronicRuntimeBasis.ExchangerEquivalentEq80Candidate :
            H5056HydronicRuntimeBasis.NominalGeneratorEquivalentUnqualified;
        var hours = combinedDiagnostic ? combinedEquivalentHours : heatingEquivalentHours;
        // Do not cap inherited equivalent duration silently.
        return new(basis, hours, calendarHours, pumpPowerKilowatts,
            H5056NormativeEquationKernel.Eq243HydronicHeatingPumpAuxiliary(pumpPowerKilowatts, hours));
    }

    /// <summary>Non-posting evaluation of independently declared or diagnostic operation.
    /// No dispatch or normative admission implied. Calendar bound is mandatory.</summary>
    public static H5056HydronicOperatingTimeReceipt Declared(double pumpPowerKilowatts, double runtimeHours, double calendarHours)
    {
        if (!double.IsFinite(calendarHours) || calendarHours < 0 || !double.IsFinite(runtimeHours) || runtimeHours < 0 || runtimeHours > calendarHours)
            throw new ArgumentOutOfRangeException(nameof(runtimeHours), "Declared circulation must be within its calendar.");
        return new(H5056HydronicRuntimeBasis.DeclaredDistributionOperation, runtimeHours, calendarHours, pumpPowerKilowatts,
            H5056NormativeEquationKernel.Eq243HydronicHeatingPumpAuxiliary(pumpPowerKilowatts, runtimeHours));
    }

    /// <summary>Eq.23 requires energy within the heating period. Continuous circulation may be
    /// apportioned by calendar days only when explicitly known; charging energy requires its own
    /// time overlap. No assumed partial-month charging schedule. Neither bound posts to Eq.19.</summary>
    public static H5056DhwPumpRecoveryBounds DhwHeatingPeriodRecovery(double circulationElectricity,
        double storageChargingElectricity, double heatingDays, double calendarDays, bool continuousCirculation)
    {
        if (!double.IsFinite(circulationElectricity) || circulationElectricity < 0 ||
            !double.IsFinite(storageChargingElectricity) || storageChargingElectricity < 0 ||
            !double.IsFinite(calendarDays) || calendarDays <= 0 || !double.IsFinite(heatingDays) ||
            heatingDays < 0 || heatingDays > calendarDays + 1e-8)
            throw new ArgumentOutOfRangeException(nameof(heatingDays));
        if (heatingDays == 0) return new(0, 0);
        var all = H5056NormativeEquationKernel.Eq23DhwPumpRecoveredHeat(
            H5056NormativeEquationKernel.Eq225DhwDistributionPumpAuxiliaryForRecovery(circulationElectricity, storageChargingElectricity));
        if (Math.Abs(heatingDays - calendarDays) <= 1e-8) return new(all, all);
        var circulationWithin = continuousCirculation ? circulationElectricity * heatingDays / calendarDays : 0;
        return new(H5056NormativeEquationKernel.Eq23DhwPumpRecoveredHeat(circulationWithin),
            continuousCirculation ? H5056NormativeEquationKernel.Eq23DhwPumpRecoveredHeat(
                H5056NormativeEquationKernel.Eq225DhwDistributionPumpAuxiliaryForRecovery(circulationWithin, storageChargingElectricity)) : all);
    }

    /// <summary>Exact Eq.23/225 reporting from independently established overlap energy.
    /// Never posts to Eq.19 or the Eq.38/143 WV+WT generator credit.</summary>
    public static double DhwRecoveryFromDeclaredOverlap(double circulationTotal, double storageTotal,
        double circulationWithinHeating, double storageWithinHeating)
    {
        if (new[] { circulationTotal, storageTotal, circulationWithinHeating, storageWithinHeating }
            .Any(x => !double.IsFinite(x) || x < 0) || circulationWithinHeating > circulationTotal || storageWithinHeating > storageTotal)
            throw new ArgumentOutOfRangeException(nameof(circulationWithinHeating), "Recovery overlap must be within its own service energy.");
        return H5056NormativeEquationKernel.Eq23DhwPumpRecoveredHeat(
            H5056NormativeEquationKernel.Eq225DhwDistributionPumpAuxiliaryForRecovery(circulationWithinHeating, storageWithinHeating));
    }

    /// <summary>Independently rated heating-only equivalent duration; no sizing or clipping.</summary>
    public static H5056HydronicOperatingTimeReceipt RatedHeating(double requiredHeat, double rating, double pumpPower,
        double calendarHours, H5056HydronicRuntimeBasis basis)
    {
        if (basis is not (H5056HydronicRuntimeBasis.ExchangerEq80IndependentRatingConditional or H5056HydronicRuntimeBasis.BuildingDesignEquivalentUnqualified)
            || !double.IsFinite(requiredHeat) || requiredHeat < 0 || !double.IsFinite(rating) || rating <= 0)
            throw new ArgumentOutOfRangeException(nameof(rating));
        return Declared(pumpPower, requiredHeat / rating, calendarHours) with { Basis = basis };
    }

    /// <summary>Liquid-pump recovery receipt only. Eq.19 excludes auxiliary gains from normative utilization.
    /// Eq.240's full distribution-energy boundary in air-heating systems requires separate reconciliation.</summary>
    public static double LiquidPumpRecoveryKilowattHours(double circulationElectricity, double storageChargingElectricity) =>
        H5056NormativeEquationKernel.Eq22HeatingPumpRecoveredHeat(
            H5056NormativeEquationKernel.Eq240HeatingDistributionPumpAuxiliaryForRecovery(circulationElectricity, storageChargingElectricity));
}
