using IVANCALC.Eaw.Core.Normative;

namespace IVANCALC.Eaw.Core.Trace;

/// <summary>One reproducible calculation step. No user-interface formatting belongs here.</summary>
public sealed record CalculationTraceEntry(
    string StepId,
    NormReference NormReference,
    IReadOnlyDictionary<string, double> NumericInputs,
    IReadOnlyDictionary<string, string> TextInputs,
    IReadOnlyDictionary<string, double> NumericOutputs,
    string UnitSystem,
    string? Comment = null);

public sealed record CalculationTrace(IReadOnlyList<CalculationTraceEntry> Entries);
