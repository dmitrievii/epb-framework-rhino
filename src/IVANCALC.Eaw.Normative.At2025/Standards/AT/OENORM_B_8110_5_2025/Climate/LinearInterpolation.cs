namespace IVANCALC.Eaw.Normative.At2025.Climate;

internal readonly record struct InterpolationBracket(
    double Lower,
    double Upper,
    double UpperWeight)
{
    public static InterpolationBracket Resolve(IReadOnlyList<double> nodes, double value, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        if (nodes.Count == 0)
            throw new ArgumentException("At least one interpolation node is required.", nameof(nodes));
        if (!double.IsFinite(value))
            throw new ArgumentOutOfRangeException(parameterName, value, "Value must be finite.");

        var ordered = nodes.OrderBy(x => x).ToArray();
        if (value < ordered[0] - 1e-10 || value > ordered[^1] + 1e-10)
            throw new ArgumentOutOfRangeException(
                parameterName,
                value,
                $"Value must lie in the closed interpolation range {ordered[0]}..{ordered[^1]}.");

        foreach (var node in ordered)
        {
            if (Math.Abs(value - node) <= 1e-10)
                return new InterpolationBracket(node, node, 0.0);
        }

        for (var index = 0; index < ordered.Length - 1; index++)
        {
            var lower = ordered[index];
            var upper = ordered[index + 1];
            if (value <= lower || value >= upper)
                continue;
            return new InterpolationBracket(lower, upper, (value - lower) / (upper - lower));
        }

        throw new InvalidOperationException("Interpolation bracket could not be resolved.");
    }

    public double Interpolate(double lowerValue, double upperValue) =>
        Lower == Upper ? lowerValue : lowerValue + UpperWeight * (upperValue - lowerValue);
}
