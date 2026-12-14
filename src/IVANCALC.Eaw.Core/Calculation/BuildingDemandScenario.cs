using IVANCALC.Eaw.Core.Model;

namespace IVANCALC.Eaw.Core.Calculation;
public enum VentilationBasis { RealVentilation, ReferenceVentilation }
public enum RecoverableGainBasis { Excluded, Included }
public enum LightingGainBasis { UsageProfileDefault, ExternalLightingTransfer }

public sealed record BuildingDemandScenario(
    string Id,
    ClimateBasis ClimateBasis,
    VentilationBasis VentilationBasis,
    RecoverableGainBasis RecoverableGainBasis,
    LightingGainBasis LightingGainBasis);

public static class StandardBuildingDemandScenarios
{
    public static BuildingDemandScenario RealReferenceClimate { get; } = new("REAL_RK", ClimateBasis.Reference, VentilationBasis.RealVentilation, RecoverableGainBasis.Excluded, LightingGainBasis.UsageProfileDefault);
    public static BuildingDemandScenario ReferenceReferenceClimate { get; } = new("REFERENCE_RK", ClimateBasis.Reference, VentilationBasis.ReferenceVentilation, RecoverableGainBasis.Excluded, LightingGainBasis.UsageProfileDefault);
    public static BuildingDemandScenario RealSiteClimateWithTransfers { get; } = new("REAL_SK_TRANSFERS", ClimateBasis.Site, VentilationBasis.RealVentilation, RecoverableGainBasis.Included, LightingGainBasis.ExternalLightingTransfer);
}
