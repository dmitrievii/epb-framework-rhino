using IVANCALC.Eaw.Core.Calculation.ThermalStorage;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.SolarGains;
using IVANCALC.Eaw.Normative.At2025.H5059_1;

namespace IVANCALC.Eaw.Normative.At2025.H5058_1;

/// <summary>One H 5058-1 Annex-A extreme-summer design state.</summary>
public sealed record H5058AnnexADesignStateResult(
    string StateId,
    double OutdoorTemperatureCelsius,
    double DiffuseSolarIrradianceWattsPerSquareMetre,
    double TransmissionWatts,
    double VentilationWatts,
    double TransparentSolarWatts,
    double OpaqueSolarWatts,
    double InternalGainsWatts,
    double SourceHeatFlowWatts,
    double SinkHeatFlowWatts,
    double SourceUtilizationFactor,
    double StationaryCoolingLoadKilowatts,
    double MaximumSensibleCoolingLoadKilowatts);

/// <summary>Zone-level evidence for the informative H 5058-1 Annex-A sizing route.</summary>
public sealed record H5058AnnexAZoneCapacityResult(
    ZoneId ZoneId,
    double CoolingSetpointCelsius,
    double DesignIndoorTemperatureCelsius,
    double EffectiveHeatCapacityWattHoursPerKelvin,
    double MeanAnnualTimeConstantHours,
    double DailyCoolingOperatingHours,
    double InfiltrationAirChangeRatePerHour,
    double InternalGainsCoolingWattsPerSquareMetre,
    double SpecificLightingPowerWattsPerSquareMetre,
    H5058AnnexADesignStateResult July,
    H5058AnnexADesignStateResult September);

/// <summary>Capacity-resolution result. ResolvedDefinitions are safe to pass into H5058CoolingCalculator only when IsResolved is true.</summary>
public sealed record H5058CoolingCapacityResolutionResult(
    IReadOnlyList<H5058CoolingDefinition> ResolvedDefinitions,
    IReadOnlyList<H5058AnnexAZoneCapacityResult> ZoneEvidence,
    IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool IsResolved => Diagnostics.All(x => x.Severity != DiagnosticSeverity.Error);
}

/// <summary>
/// Resolves H 5058 nominal cooling capacity ownership. Declared values are retained, the four validation
/// configurations retain their explicit fixed capacity, and AnnexAAuto evaluates informative H 5058-1
/// Annex A (A.1)-(A.21) from the physical building before H 5058 generation/auxiliary equations execute.
/// </summary>
public sealed class H5058AnnexACapacityResolver
{
    public const double LatentCapacityFactor = 1.50d;
    public const double DefaultPermittedIndoorTemperatureSwingKelvin = 2d;
    public const double WindowVentilationAirChangePerHour = 0.1d;
    public const double AirVolumetricHeatCapacityWhPerM3K = 0.34d;
    private const double OutdoorSurfaceResistanceM2KPerW = 0.04d;
    private const double SkyTemperatureDifferenceKelvin = 10d;
    private const double ExteriorLongwaveEmissivity = 0.9d;
    private const double StefanBoltzmann = 5.67e-8d;
    private const double EffectiveSkySurfaceTemperatureCelsius = 10d;
    private const double AnnexAGlazingCorrection = 0.98d;
    private const double AnnexAGlazingYieldFactor = 0.90d;
    private const double AnnexAReferenceCoolingSetpointCelsius = 24d;

    private readonly B8110SolarFactorCatalog _solarFactors = new();

    private sealed record DesignClimate(string Id, double OutdoorCelsius, double DiffuseWm2, IReadOnlyDictionary<int,double> IrradianceWm2);

    private static readonly DesignClimate July = new(
        "JULY", 24.4d, 143d,
        new Dictionary<int,double> { [0]=886d,[45]=534d,[90]=718d,[135]=617d,[180]=469d,[225]=617d,[270]=718d,[315]=534d });
    private static readonly DesignClimate September = new(
        "SEPTEMBER", 20.3d, 117d,
        new Dictionary<int,double> { [0]=845d,[45]=363d,[90]=600d,[135]=783d,[180]=783d,[225]=783d,[270]=600d,[315]=363d });
    // Table A.1 has an explicit north 90° row different from the horizontal row. Keep it outside the compass map.
    private const double JulyNorthVerticalWm2 = 146d;
    private const double SeptemberNorthVerticalWm2 = 27d;

    public H5058CoolingCapacityResolutionResult Resolve(
        EawProject project,
        IReadOnlyList<H5058CoolingDefinition>? definitions,
        TransmissionConductanceResult transmission,
        VentilationConductanceResult ventilation,
        ThermalStorageResult storage,
        H5059LightingResult? lighting,
        IUsageProfileService profiles)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(transmission);
        ArgumentNullException.ThrowIfNull(ventilation);
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(profiles);

        var diagnostics = new List<Diagnostic>();
        var defs = (definitions ?? Array.Empty<H5058CoolingDefinition>()).ToArray();
        if (defs.Length == 0)
            return new H5058CoolingCapacityResolutionResult(defs, Array.Empty<H5058AnnexAZoneCapacityResult>(), diagnostics);

        var zoneEvidence = new Dictionary<string,H5058AnnexAZoneCapacityResult>(StringComparer.Ordinal);
        var resolved = new List<H5058CoolingDefinition>(defs.Length);
        foreach (var definition in defs)
        {
            switch (definition.CapacityResolutionMode)
            {
                case H5058CoolingCapacityResolutionMode.Declared:
                    if (!ValidPositive(definition.NominalCoolingCapacityKilowatts))
                    {
                        diagnostics.Add(Error("EAW-H5058-CAP-001", $"Declared cooling definition '{definition.SourceId}' requires a positive nominal cooling capacity.", definition.SourceId));
                        resolved.Add(definition);
                        continue;
                    }
                    resolved.Add(definition with { CapacityResolutionSource = string.IsNullOrWhiteSpace(definition.CapacityResolutionSource) ? "DECLARED_OR_PROJECT" : definition.CapacityResolutionSource });
                    break;

                case H5058CoolingCapacityResolutionMode.ValidationFixed:
                    if (!ValidPositive(definition.NominalCoolingCapacityKilowatts))
                    {
                        diagnostics.Add(Error("EAW-H5058-CAP-002", $"Validation-fixed cooling definition '{definition.SourceId}' has no positive fixed capacity.", definition.SourceId));
                        resolved.Add(definition);
                        continue;
                    }
                    resolved.Add(definition with { CapacityResolutionSource = "H5058_2_VALIDATION_FIXED" });
                    break;

                case H5058CoolingCapacityResolutionMode.AnnexAAuto:
                {
                    var evidence = new List<H5058AnnexAZoneCapacityResult>();
                    foreach (var zoneId in definition.ZoneIds.Distinct())
                    {
                        if (!TryResolveZone(project, zoneId, transmission, ventilation, storage, lighting, profiles, diagnostics, out var zoneResult))
                            continue;
                        evidence.Add(zoneResult!);
                        zoneEvidence[zoneId.Value] = zoneResult!;
                    }
                    if (evidence.Count != definition.ZoneIds.Distinct().Count())
                    {
                        diagnostics.Add(Error("EAW-H5058-CAP-003", $"Annex-A auto capacity for '{definition.SourceId}' is incomplete because not every served zone has a closed sizing state.", definition.SourceId));
                        resolved.Add(definition);
                        continue;
                    }

                    // Coincident system sizing: sum each extreme design state across the simultaneously served zones,
                    // choose the governing state, then apply the Annex-A latent capacity factor once to the system.
                    var julySensible = evidence.Sum(x => x.July.MaximumSensibleCoolingLoadKilowatts);
                    var septemberSensible = evidence.Sum(x => x.September.MaximumSensibleCoolingLoadKilowatts);
                    var governing = julySensible >= septemberSensible ? "JULY" : "SEPTEMBER";
                    var sensible = Math.Max(julySensible, septemberSensible);
                    var nominal = sensible * LatentCapacityFactor;
                    if (!ValidPositive(nominal))
                    {
                        diagnostics.Add(Error("EAW-H5058-CAP-004", $"Annex-A auto capacity for '{definition.SourceId}' resolved to {nominal:0.###} kW; H 5058 generation requires a positive capacity.", definition.SourceId));
                        resolved.Add(definition);
                        continue;
                    }

                    var machines = ResolveMachines(definition, nominal, diagnostics);
                    var updated = definition with
                    {
                        NominalCoolingCapacityKilowatts = nominal,
                        GeneratorMachines = machines,
                        CapacityResolutionSource = FormattableString.Invariant($"ONORM_H_5058_1_2025_ANNEX_A:{governing}:SENSIBLE={sensible:0.###}kW:LATENT_FACTOR={LatentCapacityFactor:0.00}"),
                    };
                    resolved.Add(updated);
                    diagnostics.Add(Info("EAW-H5058-CAP-100", $"'{definition.SourceId}' nominal cooling capacity resolved by informative H 5058-1 Annex A: July sensible={julySensible:0.###} kW, September sensible={septemberSensible:0.###} kW, governing={governing}, nominal including latent factor {LatentCapacityFactor:0.00}={nominal:0.###} kW.", definition.SourceId));
                    break;
                }
                default:
                    diagnostics.Add(Error("EAW-H5058-CAP-099", $"Unsupported capacity-resolution mode '{definition.CapacityResolutionMode}'.", definition.SourceId));
                    resolved.Add(definition);
                    break;
            }
        }

        return new H5058CoolingCapacityResolutionResult(resolved, zoneEvidence.Values.OrderBy(x=>x.ZoneId.Value,StringComparer.Ordinal).ToArray(), diagnostics);
    }

    private bool TryResolveZone(
        EawProject project,
        ZoneId zoneId,
        TransmissionConductanceResult transmission,
        VentilationConductanceResult ventilation,
        ThermalStorageResult storage,
        H5059LightingResult? lighting,
        IUsageProfileService profiles,
        List<Diagnostic> diagnostics,
        out H5058AnnexAZoneCapacityResult? result)
    {
        result = null;
        var zone = project.UseZones.FirstOrDefault(x => x.Id == zoneId);
        var trans = transmission.Zones.FirstOrDefault(x => x.ZoneId == zoneId);
        var vent = ventilation.Zones.FirstOrDefault(x => x.ZoneId == zoneId);
        var thermal = storage.Zones.FirstOrDefault(x => x.ZoneId == zoneId);
        if (zone is null || trans is null || vent is null || thermal is null)
        {
            diagnostics.Add(Error("EAW-H5058-CAP-010", $"Zone '{zoneId.Value}' is missing project/transmission/ventilation/storage evidence required by Annex A.", zoneId.Value));
            return false;
        }
        ResolvedUsageProfile profile;
        try { profile = zone.ResolveUsageProfile(profiles); }
        catch (Exception ex)
        {
            diagnostics.Add(Error("EAW-H5058-CAP-011", $"Zone '{zoneId.Value}' usage profile could not be resolved: {ex.Message}", zoneId.Value));
            return false;
        }
        if (!profile.CoolingSetpointCelsius.HasValue)
        {
            diagnostics.Add(Error("EAW-H5058-CAP-012", $"Zone '{zoneId.Value}' has an assigned cooling generator but no cooling setpoint in its use profile.", zoneId.Value));
            return false;
        }
        if (!profile.DailyCoolingHours.HasValue || !ValidPositive(profile.DailyCoolingHours.Value))
        {
            diagnostics.Add(Error("EAW-H5058-CAP-013", $"Zone '{zoneId.Value}' has no positive daily cooling operating time tc,d for Annex A Eq. (A.1).", zoneId.Value));
            return false;
        }

        var qic = profile.InternalGainsCoolingWattsPerSquareMetre ?? zone.ResidentialCoolingInternalGainsWattsPerSquareMetre;
        if (!qic.HasValue || !double.IsFinite(qic.Value) || qic.Value < 0d)
        {
            diagnostics.Add(Error("EAW-H5058-CAP-014", $"Zone '{zoneId.Value}' has no source-resolved q_i,c. Residential cooling requires the explicit project override; non-residential profiles require the B 8110-5 value.", zoneId.Value));
            return false;
        }

        if (!TryLightingPower(lighting, zoneId, out var lightingPower))
        {
            diagnostics.Add(Error("EAW-H5058-CAP-015", $"Zone '{zoneId.Value}' has no resolved H 5059 specific lighting power p_spez required by Annex A Eq. (A.21).", zoneId.Value));
            return false;
        }

        var timeConstants = thermal.TimeConstantCoolingHours.ToArray();
        if (timeConstants.Length != 12 || timeConstants.Any(x => !double.IsFinite(x) || x < 0d))
        {
            diagnostics.Add(Error("EAW-H5058-CAP-016", $"Zone '{zoneId.Value}' has invalid cooling time constants for Annex A.", zoneId.Value));
            return false;
        }
        var tau = timeConstants.Average();
        var cWhK = thermal.EffectiveHeatCapacityWattHoursPerKelvin;
        if (!ValidPositive(cWhK))
        {
            diagnostics.Add(Error("EAW-H5058-CAP-017", $"Zone '{zoneId.Value}' has no positive effective heat capacity C for Annex A.", zoneId.Value));
            return false;
        }

        var thetaI = profile.CoolingSetpointCelsius.Value;
        var thetaDesign = (thetaI + AnnexAReferenceCoolingSetpointCelsius - 2d) / 2d;
        var july = CalculateState(project, zone, profile, trans, vent, cWhK, tau, lightingPower, qic.Value, thetaDesign, July, monthIndex: 6);
        var september = CalculateState(project, zone, profile, trans, vent, cWhK, tau, lightingPower, qic.Value, thetaDesign, September, monthIndex: 8);
        result = new H5058AnnexAZoneCapacityResult(zoneId, thetaI, thetaDesign, cWhK, tau, profile.DailyCoolingHours.Value,
            vent.InfiltrationAirChangeRatePerHour, qic.Value, lightingPower, july, september);
        return true;
    }

    private H5058AnnexADesignStateResult CalculateState(
        EawProject project,
        EawUseZone zone,
        ResolvedUsageProfile profile,
        IVANCALC.Eaw.Core.Calculation.Transmission.ZoneTransmissionResult transmission,
        ZoneVentilationConductanceResult ventilation,
        double cWhK,
        double tauHours,
        double lightingPowerWm2,
        double qicWm2,
        double thetaDesignC,
        DesignClimate climate,
        int monthIndex)
    {
        var delta = Math.Abs(climate.OutdoorCelsius - thetaDesignC);
        var pT = transmission.TotalTransmissionConductanceCoolingWattsPerKelvin * delta;
        var lV = (WindowVentilationAirChangePerHour + ventilation.InfiltrationAirChangeRatePerHour)
            * AirVolumetricHeatCapacityWhPerM3K * zone.ConditionedGrossVolumeCubicMetres;
        var pV = lV * delta;
        var pSTrans = TransparentSolar(project, zone.Id, climate, monthIndex);
        var pSOpaque = OpaqueSolar(project, zone.Id, climate);
        var pI = (qicWm2 + lightingPowerWm2) * zone.ConditionedGrossFloorAreaSquareMetres;
        var pS = pSTrans + pSOpaque;

        double pSource, pSink;
        if (thetaDesignC < climate.OutdoorCelsius)
        {
            pSource = pT + pV + pS + pI;
            pSink = 0d;
        }
        else if (thetaDesignC > climate.OutdoorCelsius)
        {
            pSource = pS + pI;
            pSink = pT + pV;
        }
        else
        {
            pSource = pS + pI;
            pSink = 0d;
        }
        var eta = pSource > 1e-12 ? pSink / pSource : 0d;
        var pcStat = (1d - eta) * pSource / 1000d;
        var tc = profile.DailyCoolingHours!.Value;
        var rawPcMax = 0.8d * pcStat * (1d + 0.3d * Math.Exp(-tauHours / 120d))
            - cWhK / 60d * (DefaultPermittedIndoorTemperatureSwingKelvin - 2d) / 1000d
            + cWhK / 40d * (12d / tc - 1d) / 1000d;
        var pcMax = Math.Max(0d, rawPcMax);
        return new H5058AnnexADesignStateResult(climate.Id, climate.OutdoorCelsius, climate.DiffuseWm2,
            pT, pV, pSTrans, pSOpaque, pI, pSource, pSink, eta, pcStat, pcMax);
    }

    private double TransparentSolar(EawProject project, ZoneId zoneId, DesignClimate climate, int monthIndex)
    {
        var direct = 0d;
        var diffuseArea = 0d;
        foreach (var w in project.TransparentElements.Where(x => x.ZoneId == zoneId && x.BoundaryType == BoundaryType.OutdoorAir))
        {
            var glazingArea = w.GrossAreaSquareMetres * w.EffectiveGlazingFraction;
            var activation = w.Shading.ControlMode == ShadingControlMode.UserDefinedSchedule
                ? w.Shading.UserDefinedActivationFraction?[monthIndex] ?? 0d
                : _solarFactors.ResolveActivationFraction(w.Shading.ControlMode);
            var gTot = w.Shading.TotalSolarEnergyTransmittanceActivated ?? w.SolarEnergyTransmittance;
            var effectiveG = gTot * activation + w.SolarEnergyTransmittance * (1d - activation);
            var collectorDirect = glazingArea * effectiveG * AnnexAGlazingCorrection * AnnexAGlazingYieldFactor * w.Shading.FixedShadingFactorCooling;
            direct += OrientationIrradiance(climate, w.TiltDegrees, w.AzimuthDegrees) * collectorDirect;
            diffuseArea += glazingArea * w.SolarEnergyTransmittance * AnnexAGlazingCorrection;
        }
        return Math.Max(direct, climate.DiffuseWm2 * diffuseArea);
    }

    private static double OpaqueSolar(EawProject project, ZoneId zoneId, DesignClimate climate)
    {
        var hr = 4d * ExteriorLongwaveEmissivity * StefanBoltzmann * Math.Pow(EffectiveSkySurfaceTemperatureCelsius + 273d, 3d);
        var total = 0d;
        foreach (var e in project.OpaqueElements.Where(x => x.ZoneId == zoneId && x.BoundaryType == BoundaryType.OutdoorAir))
        {
            var ff = e.TiltDegrees <= 45d ? 1d : 0.5d;
            var irradiance = OrientationIrradiance(climate, e.TiltDegrees, e.AzimuthDegrees);
            total += OutdoorSurfaceResistanceM2KPerW * e.ThermalTransmittanceWattsPerSquareMetreKelvin * e.AreaSquareMetres
                * (e.SolarAbsorptance * irradiance - ff * hr * SkyTemperatureDifferenceKelvin);
        }
        return total;
    }

    private static double OrientationIrradiance(DesignClimate climate, double tiltDegrees, double azimuthDegrees)
    {
        if (tiltDegrees <= 60d) return climate.IrradianceWm2[0];
        var az = ((azimuthDegrees % 360d) + 360d) % 360d;
        var bin = ((int)Math.Round(az / 45d, MidpointRounding.AwayFromZero) * 45) % 360;
        if (bin == 0)
            return climate.Id == "JULY" ? JulyNorthVerticalWm2 : SeptemberNorthVerticalWm2;
        return climate.IrradianceWm2[bin];
    }

    private static bool TryLightingPower(H5059LightingResult? lighting, ZoneId zoneId, out double specificPower)
    {
        specificPower = 0d;
        var zone = lighting?.Zones.FirstOrDefault(x => x.ZoneId == zoneId);
        if (zone is null || zone.Segments.Count == 0) return false;
        var covered = 0d;
        var weighted = 0d;
        foreach (var segment in zone.Segments)
        {
            if (!segment.SpecificConnectedLightingPowerWattsPerSquareMetre.HasValue) return false;
            if (!double.IsFinite(segment.AreaFraction) || segment.AreaFraction < 0d) return false;
            covered += segment.AreaFraction;
            weighted += segment.AreaFraction * segment.SpecificConnectedLightingPowerWattsPerSquareMetre.Value;
        }
        if (covered <= 1e-12) return false;
        specificPower = weighted / covered;
        return double.IsFinite(specificPower) && specificPower >= 0d;
    }

    private static IReadOnlyList<H5058GeneratorMachineDefinition>? ResolveMachines(H5058CoolingDefinition definition, double nominal, List<Diagnostic> diagnostics)
    {
        var machines = definition.GeneratorMachines;
        if (machines is null || machines.Count == 0) return null;
        if (machines.Count == 1) return new[] { machines[0] with { NominalCoolingCapacityKilowatts = nominal } };
        var total = machines.Sum(x => Math.Max(0d, x.NominalCoolingCapacityKilowatts));
        if (total <= 1e-12)
        {
            diagnostics.Add(Error("EAW-H5058-CAP-020", $"Annex-A definition '{definition.SourceId}' has multiple generator machines but no declared machine-capacity shares; the total auto capacity cannot be allocated without inventing a dispatch split.", definition.SourceId));
            return machines;
        }
        return machines.Select(x => x with { NominalCoolingCapacityKilowatts = nominal * Math.Max(0d, x.NominalCoolingCapacityKilowatts) / total }).ToArray();
    }

    private static bool ValidPositive(double value) => double.IsFinite(value) && value > 0d;
    private static Diagnostic Error(string code, string message, string? id = null) => new(code, DiagnosticSeverity.Error, message, id, "cooling.nominalCapacity");
    private static Diagnostic Info(string code, string message, string? id = null) => new(code, DiagnosticSeverity.Information, message, id, "cooling.nominalCapacity");
}
