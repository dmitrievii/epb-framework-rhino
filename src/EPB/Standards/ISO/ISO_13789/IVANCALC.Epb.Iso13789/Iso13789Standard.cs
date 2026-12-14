using IVANCALC.Epb.Core.Modules;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Core.Standards;

namespace IVANCALC.Epb.Iso13789;

public static class Iso13789Standard
{
    public const string StandardId = "EN_ISO_13789";
    public const string Edition = "EN ISO 13789:2017 / ISO 13789:2017; ÖNORM issue 2018-02-01";

    public const string SourceIssueAnnexB9TableReference = "ISO13789-SRC-001";
    public const string SourceIssueAirHeatCapacity = "ISO13789-SRC-002";
    public const string ValidationIssueTrAnnexM3 = "ISO13789-VAL-001";

    public static EpbStandardDescriptor Descriptor { get; } = new(
        StandardId,
        "Thermal performance of buildings — Transmission and ventilation heat transfer coefficients — Calculation method",
        EpbStandardKind.EuropeanStandard,
        Edition,
        new[]
        {
            new EpbModuleReference(EpbModule.M2Building, 5),
            new EpbModuleReference(EpbModule.M2Building, 6),
        },
        EpbStandardStatus.Integrated);

    public static EpbSourceReference Source(string? clause = null, string? equation = null, string? table = null, string? note = null,
        EpbSourceEvidenceStatus evidence = EpbSourceEvidenceStatus.Normative) =>
        new(StandardId, Edition, clause, equation, table, null, evidence, note);

    public static IReadOnlyList<string> SourceIssues { get; } = new[]
    {
        $"{SourceIssueAnnexB9TableReference}: Annex B Table B.9 refers to Table 9, while the main-body conventional unconditioned-space air-change-rate table is Table 7; production resolves the lookup to Table 7 and keeps the editorial mismatch explicit.",
        $"{SourceIssueAirHeatCapacity}: Table 6 prints cp = 1.008 Wh/(kg·K), whose literal product with rho = 1.205 kg/m³ is inconsistent with Clause 8's explicit 0.33 Wh/(m³·K) for airflow in m³/h. Production airflow aggregation uses the explicit Clause 8 volumetric constants; the Table-6 literal product remains diagnostic and is not treated as an official corrigendum.",
        $"{ValidationIssueTrAnnexM3}: informative ISO/TR 52019-2 Annex M.3 reports 0.33 × 150 = 59.4 W/K; formula-consistent arithmetic is 49.5 W/K. Production follows the normative formula/Clause-8 constant and preserves the TR difference as secondary validation evidence.",
    };
}
