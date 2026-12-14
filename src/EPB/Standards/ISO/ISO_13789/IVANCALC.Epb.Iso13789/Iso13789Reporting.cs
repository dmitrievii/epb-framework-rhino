namespace IVANCALC.Epb.Iso13789;

public sealed record Iso13789ReportChecklist(
    bool StandardReference,
    bool BuildingIdentification,
    bool PlansAndConditionedBoundary,
    bool EnvelopeDescription,
    bool ComponentAreasAndUValuesAndBridges,
    bool UnconditionedSpaceAirChangeRates,
    bool ComponentHeatTransferCoefficients,
    bool TotalTransmissionCoefficient,
    bool VentilationCoefficient,
    bool VariableUValueExtremesIfApplicable,
    bool DeviationsAndRationale)
{
    public bool IsComplete => StandardReference && BuildingIdentification && PlansAndConditionedBoundary && EnvelopeDescription && ComponentAreasAndUValuesAndBridges && UnconditionedSpaceAirChangeRates && ComponentHeatTransferCoefficients && TotalTransmissionCoefficient && VentilationCoefficient && VariableUValueExtremesIfApplicable && DeviationsAndRationale;
}

public static class Iso13789Reporting
{
    public static double ThreeSignificantFigures(double value) => RoundSignificant(value, 3);

    public static double RoundSignificant(double value, int digits)
    {
        if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
        if (digits < 1) throw new ArgumentOutOfRangeException(nameof(digits));
        if (value == 0) return 0;
        var scale = Math.Pow(10, digits - 1 - Math.Floor(Math.Log10(Math.Abs(value))));
        return Math.Round(value * scale, MidpointRounding.AwayFromZero) / scale;
    }

    public static void RequireClause10Complete(Iso13789ReportChecklist checklist)
    {
        ArgumentNullException.ThrowIfNull(checklist);
        if (!checklist.IsComplete) throw new InvalidOperationException("ISO 13789 Clause 10 report checklist is incomplete.");
    }
}
