using System.Collections.ObjectModel;
using System.Reflection;
using System.Text.Json;

namespace IVANCALC.Eaw.Normative.At2025.Climate;

/// <summary>Thread-safe, read-only access to the compiled AT-OIB6-2025 climate package.</summary>
public sealed class At2025ClimateDataRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly Assembly _assembly;
    private readonly Lazy<LocationClimateDataset> _locations;
    private readonly Lazy<TemperatureRegressionDataset> _temperatures;
    private readonly Lazy<IrradiationRegressionDataset> _irradiation;
    private readonly Lazy<ClimateAmplitudeDataset> _amplitudes;
    private readonly Lazy<TranspositionFactorDataset> _transposition;
    private readonly Lazy<ReferenceClimateDataset> _referenceClimate;
    private readonly Lazy<UsageProfileDataset> _usageProfiles;
    private readonly Lazy<IReadOnlyDictionary<int, LocationClimateRecord>> _locationsByNumber;
    private readonly Lazy<IReadOnlyDictionary<string, UsageProfileRecord>> _usageProfilesById;

    public At2025ClimateDataRepository()
    {
        _assembly = typeof(At2025ClimateDataRepository).Assembly;
        _locations = NewLazy<LocationClimateDataset>("location-climate-index.json");
        _temperatures = NewLazy<TemperatureRegressionDataset>("temperature-regression-coefficients.json");
        _irradiation = NewLazy<IrradiationRegressionDataset>("global-irradiation-regression-coefficients.json");
        _amplitudes = NewLazy<ClimateAmplitudeDataset>("semi-synthetic-climate-amplitudes.json");
        _transposition = NewLazy<TranspositionFactorDataset>("transposition-factors.json");
        _referenceClimate = NewLazy<ReferenceClimateDataset>("reference-climate.json");
        _usageProfiles = NewLazy<UsageProfileDataset>("usage-profiles.json");
        _locationsByNumber = new Lazy<IReadOnlyDictionary<int, LocationClimateRecord>>(
            () => new ReadOnlyDictionary<int, LocationClimateRecord>(
                Locations.Records.ToDictionary(x => x.CadastralCommunityNumber)),
            LazyThreadSafetyMode.ExecutionAndPublication);
        _usageProfilesById = new Lazy<IReadOnlyDictionary<string, UsageProfileRecord>>(
            () => new ReadOnlyDictionary<string, UsageProfileRecord>(
                UsageProfiles.Profiles.ToDictionary(x => x.Id, StringComparer.Ordinal)),
            LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public LocationClimateDataset Locations => _locations.Value;
    public TemperatureRegressionDataset TemperatureRegression => _temperatures.Value;
    public IrradiationRegressionDataset IrradiationRegression => _irradiation.Value;
    public ClimateAmplitudeDataset ClimateAmplitudes => _amplitudes.Value;
    public TranspositionFactorDataset TranspositionFactors => _transposition.Value;
    public ReferenceClimateDataset ReferenceClimate => _referenceClimate.Value;
    public UsageProfileDataset UsageProfiles => _usageProfiles.Value;

    public LocationClimateRecord GetLocationByCadastralCommunityNumber(int number) =>
        _locationsByNumber.Value.TryGetValue(number, out var location)
            ? location
            : throw new KeyNotFoundException($"No OIB climate location exists for cadastral-community number {number}.");

    public IReadOnlyList<LocationClimateRecord> FindLocationsByName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return Locations.Records
            .Where(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }

    public UsageProfileRecord GetUsageProfile(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return _usageProfilesById.Value.TryGetValue(id, out var profile)
            ? profile
            : throw new KeyNotFoundException($"Unknown usage profile '{id}'.");
    }

    private Lazy<T> NewLazy<T>(string suffix) =>
        new(() => Load<T>(suffix), LazyThreadSafetyMode.ExecutionAndPublication);

    private T Load<T>(string suffix)
    {
        var resource = _assembly.GetManifestResourceNames()
            .SingleOrDefault(x => x.EndsWith(suffix, StringComparison.Ordinal));
        if (resource is null)
            throw new InvalidOperationException($"Missing embedded climate resource ending with '{suffix}'.");
        using var stream = _assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Cannot open '{resource}'.");
        return JsonSerializer.Deserialize<T>(stream, JsonOptions)
            ?? throw new InvalidDataException($"Embedded resource '{resource}' is empty.");
    }
}
