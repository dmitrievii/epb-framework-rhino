namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

public enum H5056GeneratorSinkPolicy { LegacyMonthlyCircuit, MonthlyGeneratorLinear, IntervalGeneratorLinear }

/// <summary>Validation-only §5.3 generator-side temperature without emitter exponent.
/// The substitution of interval temperature into monthly Eq.5 is a hypothesis, not an admitted rule.</summary>
public static class H5056GeneratorSinkDiagnostic
{
    public static Func<int,double>? Selector(H5056GeneratorSinkPolicy policy, H5056HeatingCircuitMonthDiagnostics month, double indoor, double designFlow)
    {
        if (policy == H5056GeneratorSinkPolicy.LegacyMonthlyCircuit) return null;
        if (!Enum.IsDefined(policy)) throw new ArgumentOutOfRangeException(nameof(policy));
        if (!double.IsFinite(indoor) || !double.IsFinite(designFlow) || designFlow < indoor)
            throw new InvalidOperationException("B11J: invalid design temperatures.");
        if (month.CircuitControlMode == "Constant") return _ => designFlow;
        if (month.HeatingCircuitLoad is not double load || month.HeatingLimitTemperatureCelsius is not double limit)
            throw new InvalidOperationException("B11J: unresolved sliding circuit state.");
        return j => H5056NormativeEquationKernel.Eq3Or4SlidingCircuitTemperature(
            policy == H5056GeneratorSinkPolicy.MonthlyGeneratorLinear ? load : H5056NormativeEquationKernel.Eq5HeatingCircuitLoad(limit,j,month.NormalOutdoorTemperatureCelsius),
            1,designFlow,indoor,indoor);
    }
}
