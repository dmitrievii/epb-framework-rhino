using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Static nameplate and explicitly-declared maximum capacity envelope.
/// Heating load time series and source-temperature power derating are Calculate-owned.
/// This is NOT a normative H5056 bivalent monthly load allocator.</summary>
public sealed record EawGenerationCapacityEnvelope(
    string Mode, double? PrimaryNominalKilowatts, double? SecondaryNominalKilowatts,
    double? PrimaryAvailableMaximumKilowatts, double? SecondaryAvailableMaximumKilowatts,
    double? CombinedAvailableMaximumKilowatts, double? BivalenceTemperatureCelsius,
    bool CanCalculateCertifiedH5056, string RegulatoryStatus);


/// <summary>Binary-compatible legacy facade for existing EPB Rhino integrations.
/// The domain implementation is the single calculation authority.
/// Keep this name and signature for saved projects and external callers.</summary>
public static class HeatGenerationCapacityResolver
{
    public static EawGenerationCapacityEnvelope Resolve(EawHeatGeneratorData generator)
        => global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.GeneratorCapacityEnvelopeResolver.Resolve(generator);
}
