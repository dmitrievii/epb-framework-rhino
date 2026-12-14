using IVANCALC.Epb.Core.Modules;

namespace IVANCALC.Epb.Core.Standards;

public enum EpbStandardStatus
{
    CatalogueOnly,
    Planned,
    FoundationReady,
    Integrated,
    Validated,
    LegacyReference,
}

public enum EpbStandardKind
{
    InternationalStandard,
    EuropeanStandard,
    NationalStandard,
    TechnicalReport,
    Regulation,
    LegacyStandard,
}

/// <summary>Identity and EPB responsibility of a standard. Formula code is owned by the standard, never by a module alias.</summary>
public sealed record EpbStandardDescriptor(
    string Id,
    string Title,
    EpbStandardKind Kind,
    string? Edition,
    IReadOnlyList<EpbModuleReference> Modules,
    EpbStandardStatus Status);
