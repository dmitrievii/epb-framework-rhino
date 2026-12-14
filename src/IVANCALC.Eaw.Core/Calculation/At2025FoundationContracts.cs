using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Core.Calculation;

/// <summary>Runtime identity of the reconciled Austrian 2025 interpretation profile.</summary>
public static class At2025InterpretationProfile
{
    public const string Id = "AT2025-Reconciled-Interpretation-Profile";
    public const string Version = "1.1-phase1";
    public const string Status = "FOUNDATIONS_AND_CROSS_STANDARD_CONTRACTS";
}

/// <summary>One authoritative resolver for the B 8110-6-1 monthly time symbol t.</summary>
public static class At2025MonthlyTime
{
    private static readonly double[] CalendarHours = { 744, 672, 744, 720, 744, 720, 744, 744, 720, 744, 720, 744 };

    public static double ResolveHours(ResolvedUsageProfile profile, int zeroBasedMonth, MonthlyTimeBasisPolicy policy = At2025MonthlyTimeBasis.Production)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (zeroBasedMonth is < 0 or >= 12) throw new ArgumentOutOfRangeException(nameof(zeroBasedMonth));
        return policy switch
        {
            MonthlyTimeBasisPolicy.UsageDaysTimesDailyUsageHours => profile.MonthlyUsageHours[zeroBasedMonth],
            MonthlyTimeBasisPolicy.CalendarMonthHours => CalendarHours[zeroBasedMonth],
            _ => throw new ArgumentOutOfRangeException(nameof(policy), policy, "Unknown monthly-time interpretation.")
        };
    }

    public static IReadOnlyList<double> ResolveHours(ResolvedUsageProfile profile, MonthlyTimeBasisPolicy policy = At2025MonthlyTimeBasis.Production) =>
        Enumerable.Range(0, 12).Select(m => ResolveHours(profile, m, policy)).ToArray();
}

/// <summary>Energy-level marker used at cross-standard module boundaries.</summary>
public interface IAt2025EnergyLevel { static abstract string Id { get; } }
public readonly struct UsefulEnergyLevel : IAt2025EnergyLevel { public static string Id => "USEFUL"; }
public readonly struct SystemLossEnergyLevel : IAt2025EnergyLevel { public static string Id => "SYSTEM_LOSS"; }
public readonly struct FinalEnergyLevel : IAt2025EnergyLevel { public static string Id => "FINAL"; }
public readonly struct AuxiliaryElectricityLevel : IAt2025EnergyLevel { public static string Id => "AUX_ELECTRICITY"; }
public readonly struct OnSiteGenerationLevel : IAt2025EnergyLevel { public static string Id => "ONSITE_GENERATION"; }
public readonly struct ExportEnergyLevel : IAt2025EnergyLevel { public static string Id => "EXPORT"; }
public readonly struct RecoverableLossEnergyLevel : IAt2025EnergyLevel { public static string Id => "RECOVERABLE_LOSS"; }

/// <summary>
/// Strongly typed monthly transfer across normative-module boundaries. The generic level tag prevents
/// useful energy, final energy, auxiliary electricity and on-site generation from being interchangeable
/// by accident. Values remain raw/unrounded.
/// </summary>
public sealed record MonthlyEnergyTransfer<TLevel>(
    ZoneId ZoneId,
    MonthlyValues<EnergyKWh> Energy,
    string SourceStandard,
    string TargetStandard,
    string QuantitySymbol,
    string InterpretationId,
    string SourceId)
    where TLevel : struct, IAt2025EnergyLevel
{
    public string EnergyLevel => TLevel.Id;

    public MonthlyEnergyTransfer<TLevel> Validate()
    {
        ArgumentNullException.ThrowIfNull(Energy);
        if (string.IsNullOrWhiteSpace(SourceStandard)) throw new ArgumentException("Source standard is required.");
        if (string.IsNullOrWhiteSpace(TargetStandard)) throw new ArgumentException("Target standard is required.");
        if (string.IsNullOrWhiteSpace(QuantitySymbol)) throw new ArgumentException("Quantity symbol is required.");
        if (string.IsNullOrWhiteSpace(InterpretationId)) throw new ArgumentException("Interpretation identity is required.");
        if (string.IsNullOrWhiteSpace(SourceId)) throw new ArgumentException("Source identity is required.");
        return this;
    }
}

public enum At2025ClimateState { ReferenceClimate, SiteClimate }
public enum At2025TransmissionState { Real, Allowable }
public enum At2025VentilationState { Real, Reference }
public enum At2025GainState { Real, Reference, Allowable, ValidationOverlay }

/// <summary>Explicit state identity for H 5050 orchestration; no state may be inferred from position in a six-item list.</summary>
public sealed record At2025CalculationStateIdentity(
    string Id,
    At2025ClimateState Climate,
    At2025TransmissionState Transmission,
    At2025VentilationState Ventilation,
    At2025GainState Gains,
    bool GainStateSourceResolved,
    string? GainStateInterpretationId);
