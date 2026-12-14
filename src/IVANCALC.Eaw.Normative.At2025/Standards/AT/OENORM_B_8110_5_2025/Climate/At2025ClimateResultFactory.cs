using IVANCALC.Eaw.Core.Model;

namespace IVANCALC.Eaw.Normative.At2025.Climate;

/// <summary>
/// Convenience adapter retained for callers that need climate without surface requests.
/// New code should use <see cref="At2025ClimateService"/> directly.
/// </summary>
public sealed class At2025ClimateResultFactory
{
    private readonly At2025ClimateService _service;

    public At2025ClimateResultFactory(At2025ClimateDataRepository repository) =>
        _service = new At2025ClimateService(repository ?? throw new ArgumentNullException(nameof(repository)));

    public ClimateResult CreateSiteClimate(int cadastralCommunityNumber, double elevationMetres) =>
        _service.Resolve(new ClimateServiceRequest(
            ClimateBasis.Site,
            cadastralCommunityNumber,
            elevationMetres));

    public ClimateResult CreateReferenceClimate() =>
        _service.Resolve(new ClimateServiceRequest(
            ClimateBasis.Reference,
            null,
            null));
}
