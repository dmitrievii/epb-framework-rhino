using System.Text.Json.Serialization;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Core.Model;

/// <summary>n50 evidence assigned to one non-overlapping set of use zones.</summary>
public sealed record AirTightnessDefinition
{
    public AirTightnessId Id { get; init; }
    public IReadOnlyList<ZoneId> ZoneIds { get; init; }
    public double AirChangeRateAt50PascalPerHour { get; init; }
    public double ReferenceVolumeCubicMetres { get; init; }
    public EvidenceType EvidenceType { get; init; }
    public ValueProvenance? Provenance { get; init; }

    [JsonConstructor]
    public AirTightnessDefinition(
        AirTightnessId id,
        IReadOnlyList<ZoneId>? zoneIds,
        double airChangeRateAt50PascalPerHour,
        double referenceVolumeCubicMetres,
        EvidenceType evidenceType,
        ValueProvenance? provenance = null)
    {
        Id = id;
        ZoneIds = (zoneIds ?? Array.Empty<ZoneId>()).ToArray();
        AirChangeRateAt50PascalPerHour = airChangeRateAt50PascalPerHour;
        ReferenceVolumeCubicMetres = referenceVolumeCubicMetres;
        EvidenceType = evidenceType;
        Provenance = provenance;
    }
}

/// <summary>
/// B 8110 ventilation input assigned to one non-overlapping set of use zones. More detailed RLT
/// system balances remain an H 5057 responsibility and enter the B 8110 kernel through an explicit
/// monthly transfer contract.
/// </summary>
public sealed record VentilationDefinition
{
    public VentilationId Id { get; init; }
    public IReadOnlyList<ZoneId> ZoneIds { get; init; }
    public VentilationMode Mode { get; init; }
    public double HygienicAirChangeRatePerHour { get; init; }
    public double? MechanicalAirFlowCubicMetresPerHour { get; init; }

    /// <summary>
    /// Product or prepared temperature ratio before the duct correction. For residential units this
    /// is eta5 when a separate moisture ratio is supplied; for non-residential units it is Phi_WRG.
    /// </summary>
    public double? HeatRecoveryTemperatureEfficiency { get; init; }

    /// <summary>Supply-side moisture ratio eta_x used only by residential equation (27).</summary>
    public double? HeatRecoveryMoistureEfficiency { get; init; }

    /// <summary>Explicit f_WRG applied according to equation (26). Defaults to one.</summary>
    public double HeatRecoveryDuctCorrectionFactor { get; init; }

    /// <summary>Fraction of the energetically effective zone volume directly or by cascade served by mechanical ventilation.</summary>
    public double MechanicalVentilatedVolumeFraction { get; init; }

    /// <summary>Ground heat-exchanger temperature-change ratio for heating.</summary>
    public double GroundHeatExchangerEfficiencyHeating { get; init; }

    /// <summary>Ground heat-exchanger temperature-change ratio for cooling; negative values represent precooling.</summary>
    public double GroundHeatExchangerEfficiencyCooling { get; init; }

    public bool NightVentilationAvailable { get; init; }
    public bool SummerBypassAvailable { get; init; }
    public EvidenceType EvidenceType { get; init; }
    public ValueProvenance? Provenance { get; init; }

    /// <summary>
    /// JSON constructor. Parameter names and CLR types intentionally match the public properties exactly;
    /// System.Text.Json constructor binding requires this contract. The optional NaN sentinel is used only
    /// when older JSON omits the mechanical volume fraction; strict JSON input still rejects named NaN.
    /// </summary>
    [JsonConstructor]
    public VentilationDefinition(
        VentilationId id,
        IReadOnlyList<ZoneId>? zoneIds,
        VentilationMode mode,
        double hygienicAirChangeRatePerHour,
        double? mechanicalAirFlowCubicMetresPerHour,
        double? heatRecoveryTemperatureEfficiency,
        double? heatRecoveryMoistureEfficiency,
        double heatRecoveryDuctCorrectionFactor,
        double groundHeatExchangerEfficiencyHeating,
        double groundHeatExchangerEfficiencyCooling,
        bool nightVentilationAvailable,
        bool summerBypassAvailable,
        EvidenceType evidenceType,
        ValueProvenance? provenance,
        double mechanicalVentilatedVolumeFraction = double.NaN)
    {
        Id = id;
        ZoneIds = (zoneIds ?? Array.Empty<ZoneId>()).ToArray();
        Mode = mode;
        HygienicAirChangeRatePerHour = hygienicAirChangeRatePerHour;
        MechanicalAirFlowCubicMetresPerHour = mechanicalAirFlowCubicMetresPerHour;
        HeatRecoveryTemperatureEfficiency = heatRecoveryTemperatureEfficiency;
        HeatRecoveryMoistureEfficiency = heatRecoveryMoistureEfficiency;
        HeatRecoveryDuctCorrectionFactor = heatRecoveryDuctCorrectionFactor;
        MechanicalVentilatedVolumeFraction = double.IsNaN(mechanicalVentilatedVolumeFraction)
            ? mode switch
            {
                VentilationMode.Natural => 0.0,
                VentilationMode.Mechanical => 1.0,
                _ => 0.5,
            }
            : mechanicalVentilatedVolumeFraction;
        GroundHeatExchangerEfficiencyHeating = groundHeatExchangerEfficiencyHeating;
        GroundHeatExchangerEfficiencyCooling = groundHeatExchangerEfficiencyCooling;
        NightVentilationAvailable = nightVentilationAvailable;
        SummerBypassAvailable = summerBypassAvailable;
        EvidenceType = evidenceType;
        Provenance = provenance;
    }

    /// <summary>
    /// Convenience/source-compatible constructor used by C# and Grasshopper callers. A null mechanical
    /// volume fraction retains the existing mode-derived default (0 natural, 1 mechanical, 0.5 mixed).
    /// </summary>
    public VentilationDefinition(
        VentilationId id,
        IReadOnlyList<ZoneId>? zoneIds,
        VentilationMode mode,
        double hygienicAirChangeRatePerHour,
        double? mechanicalAirFlowCubicMetresPerHour,
        double? heatRecoveryTemperatureEfficiency,
        bool nightVentilationAvailable,
        bool summerBypassAvailable,
        EvidenceType evidenceType,
        ValueProvenance? provenance = null,
        double? heatRecoveryMoistureEfficiency = null,
        double heatRecoveryDuctCorrectionFactor = 1.0,
        double? mechanicalVentilatedVolumeFraction = null,
        double groundHeatExchangerEfficiencyHeating = 0.0,
        double groundHeatExchangerEfficiencyCooling = 0.0)
        : this(
            id,
            zoneIds,
            mode,
            hygienicAirChangeRatePerHour,
            mechanicalAirFlowCubicMetresPerHour,
            heatRecoveryTemperatureEfficiency,
            heatRecoveryMoistureEfficiency,
            heatRecoveryDuctCorrectionFactor,
            groundHeatExchangerEfficiencyHeating,
            groundHeatExchangerEfficiencyCooling,
            nightVentilationAvailable,
            summerBypassAvailable,
            evidenceType,
            provenance,
            mechanicalVentilatedVolumeFraction ?? double.NaN)
    {
    }
}
