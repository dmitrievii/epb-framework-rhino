using IVANCALC.Epb.Core.Modules;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Core.Standards;

namespace IVANCALC.Epb.Iso52022;

public static class Iso52022Standard
{
    public const string Part1StandardId = "EN_ISO_52022_1";
    public const string Part3StandardId = "EN_ISO_52022_3";
    public const string Part1Edition = "EN ISO 52022-1:2017 / ISO 52022-1:2017; ÖNORM issue 2018-01-01";
    public const string Part3Edition = "EN ISO 52022-3:2017 / ISO 52022-3:2017; ÖNORM issue 2018-02-01";
    public const string SourceIssueInwardFluxSign = "ISO52022-SRC-001";

    public static EpbStandardDescriptor Part1Descriptor { get; } = new(
        Part1StandardId,
        "Energy performance of buildings — Thermal, solar and daylight properties — Part 1: Simplified calculation method for solar protection devices combined with glazing",
        EpbStandardKind.EuropeanStandard, Part1Edition,
        new[] { new EpbModuleReference(EpbModule.M2Building, 8) }, EpbStandardStatus.Integrated);

    public static EpbStandardDescriptor Part3Descriptor { get; } = new(
        Part3StandardId,
        "Energy performance of buildings — Thermal, solar and daylight properties — Part 3: Detailed calculation method for solar protection devices combined with glazing",
        EpbStandardKind.EuropeanStandard, Part3Edition,
        new[] { new EpbModuleReference(EpbModule.M2Building, 8) }, EpbStandardStatus.Integrated);

    public static EpbSourceReference Part1Source(string? clause=null,string? equation=null,string? table=null,string? note=null,EpbSourceEvidenceStatus evidence=EpbSourceEvidenceStatus.Normative) =>
        new(Part1StandardId,Part1Edition,clause,equation,table,null,evidence,note);
    public static EpbSourceReference Part3Source(string? clause=null,string? equation=null,string? table=null,string? note=null,EpbSourceEvidenceStatus evidence=EpbSourceEvidenceStatus.Normative) =>
        new(Part3StandardId,Part3Edition,clause,equation,table,null,evidence,note);
}
