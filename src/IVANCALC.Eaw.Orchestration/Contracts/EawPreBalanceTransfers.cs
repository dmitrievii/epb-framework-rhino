using IVANCALC.Eaw.Core.Calculation.InternalGains;
using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Model;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>
/// Internal typed hand-off into the B 8110 building balance. H 5059 lighting and H 5056 recoverable-DHW losses are calculated inside the orchestrator when physical definitions are supplied; RLT remains a compatibility transfer until H 5057 integration. No transport components or wires
/// are exposed on the Grasshopper canvas.
/// </summary>
public sealed record EawPreBalanceTransfers
{
    public IReadOnlyList<ZoneAnnualLightingEnergyInput> LightingInputs { get; init; }
    public IReadOnlyList<NonResidentialRltAirChangeTransfer> RltAirChangeTransfers { get; init; }
    public ExternalBalanceTransfers ExternalBalanceTransfers { get; init; }

    public EawPreBalanceTransfers(
        IReadOnlyList<ZoneAnnualLightingEnergyInput>? lightingInputs = null,
        IReadOnlyList<NonResidentialRltAirChangeTransfer>? rltAirChangeTransfers = null,
        ExternalBalanceTransfers? externalBalanceTransfers = null)
    {
        LightingInputs = (lightingInputs ?? Array.Empty<ZoneAnnualLightingEnergyInput>()).ToArray();
        RltAirChangeTransfers = (rltAirChangeTransfers ?? Array.Empty<NonResidentialRltAirChangeTransfer>()).ToArray();
        ExternalBalanceTransfers = externalBalanceTransfers ?? IVANCALC.Eaw.Core.Model.ExternalBalanceTransfers.Empty;
    }

    public static EawPreBalanceTransfers FromCurrentProjectContracts(
        EawProject project,
        IReadOnlyList<ZoneAnnualLightingEnergyInput>? lightingInputs,
        IReadOnlyList<NonResidentialRltAirChangeTransfer>? rltAirChangeTransfers) =>
        new(lightingInputs, rltAirChangeTransfers, project.ExternalBalanceTransfers);
}
