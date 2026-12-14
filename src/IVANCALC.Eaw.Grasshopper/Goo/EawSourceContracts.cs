using System;
using System.Collections.Generic;
using System.Linq;

namespace IVANCALC.Eaw.Grasshopper.Goo;

/// <summary>Opt-in, Zone-Manager-frozen topology link to an EXISTING resolved heating system.
/// HeatingSystemIndex is zero based. One plant owns one source dispatch and optional store.
/// Fractions describe an explicitly authored hydraulic priority controller; no calculated
/// equal-share fallback is permitted. The active-zone weighted allocator redistributes unused
/// shares only to zones with physical unmet thermal demand.</summary>
public sealed record EawSourceLink(
    int HeatingSystemIndex,
    IReadOnlyDictionary<string,double> AllocationWeights,
    string Source)
{
    public EawHydraulicNetwork? SharedHydraulicNetwork { get; init; }
    /// <summary>Explicit opt-in for Stage 5B, never inferred from old 4C3 auditing.
    /// Requires existing shared pump and complete thermal fractions; zone gains
    /// have independently authored radiant/convective ownership.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("EnableStage5BThermalFeedback"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("EnableStage5BThermalFeedback")] public bool EnableThermalFeedback { get; init; }
    /// <summary>Explicitly authored ordering: the thermalized pump water heat enters
    /// AFTER the store (if any) and BEFORE the distribution/emitter circuit.
    /// This cannot be inferred from an equipment catalogue or circuit name.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage5BInjectionTopology"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage5BInjectionTopology")] public string? InjectionTopology { get; init; }
    public IReadOnlyList<EawBThermalPipeSection> ThermalPipeSections { get; init; }
        = Array.Empty<EawBThermalPipeSection>();
    public void Validate()
    {
        if(HeatingSystemIndex<0 || string.IsNullOrWhiteSpace(Source) ||
           !(Source.StartsWith("PRODUCT:",StringComparison.Ordinal) ||
             Source.StartsWith("MEASURED:",StringComparison.Ordinal) ||
             Source.StartsWith("MODEL:",StringComparison.Ordinal)) ||
           AllocationWeights is null || AllocationWeights.Count==0 ||
           AllocationWeights.Any(x=>string.IsNullOrWhiteSpace(x.Key)||!double.IsFinite(x.Value)||x.Value<=0) ||
           Math.Abs(AllocationWeights.Values.Sum()-1)>1e-8)
            throw new InvalidOperationException("EN2-4C2-001: frozen source link requires positive normalized authored zone priority weights and provenance.");
    }
}
