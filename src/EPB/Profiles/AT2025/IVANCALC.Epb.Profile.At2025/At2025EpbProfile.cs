using IVANCALC.Epb.Core.Modules;
using IVANCALC.Epb.Core.Profiles;
using IVANCALC.Epb.Core.Standards;
using IVANCALC.Epb.Core.Time;

namespace IVANCALC.Epb.Profile.At2025;

/// <summary>EPB descriptor for the already validated Austrian monthly specialization. It does not replace or modify AT2025 kernels.</summary>
public static class At2025EpbProfile
{
    public static EpbCalculationProfile Descriptor { get; } = new(
        Id: "AT2025",
        DisplayName: "Austria OIB RL6 / ÖNORM 2025",
        Standards: new EpbStandardDescriptor[]
        {
            Standard("OENORM_B_8110_5_2025", "ÖNORM B 8110-5:2025", EpbModule.M1Overarching, EpbModule.M2Building),
            Standard("OENORM_B_8110_6_1_2025", "ÖNORM B 8110-6-1:2025", EpbModule.M2Building),
            Standard("OENORM_H_5050_1_2025", "ÖNORM H 5050-1:2025", EpbModule.M1Overarching),
            Standard("OENORM_H_5056_1_2025", "ÖNORM H 5056-1:2025", EpbModule.M3Heating, EpbModule.M8DomesticHotWater),
            Standard("OENORM_H_5057_1_2025", "ÖNORM H 5057-1:2025", EpbModule.M5Ventilation, EpbModule.M6Humidification, EpbModule.M7Dehumidification),
            Standard("OENORM_H_5058_1_2025", "ÖNORM H 5058-1:2025", EpbModule.M4Cooling),
            Standard("OENORM_H_5059_1_2025", "ÖNORM H 5059-1:2025", EpbModule.M9Lighting),
        },
        SupportedTimeBases: new HashSet<EpbTimeBasis> { EpbTimeBasis.Monthly },
        IsNumericallyValidated: true);

    private static EpbStandardDescriptor Standard(string id, string title, params EpbModule[] modules) => new(
        id,
        title,
        EpbStandardKind.NationalStandard,
        "2025",
        modules.Select(m => new EpbModuleReference(m)).ToArray(),
        EpbStandardStatus.Validated);
}
