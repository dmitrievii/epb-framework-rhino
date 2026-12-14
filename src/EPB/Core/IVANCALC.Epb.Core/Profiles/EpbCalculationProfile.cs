using IVANCALC.Epb.Core.Standards;
using IVANCALC.Epb.Core.Time;

namespace IVANCALC.Epb.Core.Profiles;

/// <summary>A national or methodological specialization selecting standard editions and calculation capabilities.</summary>
public sealed record EpbCalculationProfile(
    string Id,
    string DisplayName,
    IReadOnlyList<EpbStandardDescriptor> Standards,
    IReadOnlySet<EpbTimeBasis> SupportedTimeBases,
    bool IsNumericallyValidated);
