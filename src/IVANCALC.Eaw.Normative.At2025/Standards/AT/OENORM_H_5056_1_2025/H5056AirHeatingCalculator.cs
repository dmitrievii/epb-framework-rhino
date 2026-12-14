using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5057_1;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>
/// H 5057 → H 5056 §11 physical air-heating handoff. Only the source-closed central outdoor-air
/// indirect route is promoted to production. Direct/combined Qcorr allocation, mixed-air and
/// recirculation remain explicit fail-closed branches; the scalar equations stay independently testable.
/// </summary>
public static class H5056AirHeatingCalculator
{
    public const string SourceExactIndirectProfileId = "AT2025-H5056-AIR-EQ178-184-EQ188-INDIRECT-v1";
    public const string QcorrConflictBlockerId = "EAW-H5056-AIR-028";
    public const string MixedAirBlockerId = "EAW-H5056-AIR-029";
    public const string FrostRuntimeBlockerId = "EAW-H5056-AIR-030";

    public static H5056AirHeatingCalculation Resolve(
        H5057ZoneResult? rltZone,
        H5057RltDefinition? rltDefinition) => Resolve(rltZone,rltDefinition,false);

    /// <summary>Reuse the existing indirect-air pre-generator equations for a source-open
    /// shared RLT candidate. Never authorize production or manufacture a closed source.</summary>
    public static H5056AirHeatingCalculation ResolveSharedNonPosting(H5057ZoneResult zone, H5057RltDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(zone);
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.SharedFanOwner is not { } owner || definition.SourceInputsClosed || zone.SourceInputsClosed ||
            !owner.ZoneIds.Contains(zone.ZoneId.Value, StringComparer.Ordinal) || zone.VentilationId != definition.VentilationId ||
            zone.SystemKind != definition.SystemKind || zone.Conditioning != definition.Conditioning ||
            definition.AirHeating is not { SourceInputsClosed:true, Topology:H5057AirHeatingTopology.CentralOutdoorAirIndirect } ||
            definition.FrostProtection is not null)
            throw new InvalidOperationException("HF2C: shared source-open central outdoor-air indirect topology required; no production authorization.");
        var result=Resolve(zone,definition,true);
        return result with { SourceClosed=false, InterpretationProfileId="HF2C-SHARED-INDIRECT-NONPOSTING",
            Source="Existing H5056 Eq.26,179-184,188 shared reference pre-generator candidate; no AP admission or statutory posting." };
    }

    internal static H5056AirHeatingCalculation Resolve(H5057ZoneResult? rltZone,
        H5057RltDefinition? rltDefinition, bool apEquivalentComparison)
    {
        if (rltZone is null)
            return H5056AirHeatingCalculation.Zero("No H 5057 RLT result is assigned to this zone.");

        var qlh = rltZone.UsefulHeatingConditioning;
        var qcorr = rltZone.AirHeatingDemandCorrection;
        var hasAirHeating = qlh.AnnualSum > 1e-12 || qcorr.AnnualSum > 1e-12;
        var frost = rltDefinition?.FrostProtection;
        var hasFrost = frost is not null && frost.ControlKind != H5057FrostPreheaterControlKind.None;
        if (!hasAirHeating && !hasFrost)
            return H5056AirHeatingCalculation.Zero("H 5057 reports no useful air heating, Qcorr,h or frost-preheater topology.");
        if (!rltZone.SourceInputsClosed && !apEquivalentComparison)
            throw new InvalidOperationException($"EAW-H5057-XSTD-015: source-open H 5057 RLT values are downstream-ineligible for H 5056 air-heating/frost calculations. {rltZone.CoverageNote}");

        if (rltDefinition is null)
            throw new InvalidOperationException("EAW-H5056-AIR-024: positive H 5057 air-heating quantities require the typed H 5057 RLT definition at the H 5056 boundary.");
        var air = rltDefinition.AirHeating;
        if (air is null || air.Topology == H5057AirHeatingTopology.None)
            throw new InvalidOperationException($"EAW-H5056-AIR-024: positive QH,RLT,SO or Qcorr,h requires an explicit H 5056 §11 air-heating topology; the old generic efficiency-product proxy is prohibited. RLT definition source={rltDefinition.SourceId}; AirHeating topology is unassigned.");
        air.Validate();
        if (!air.SourceInputsClosed)
            throw new InvalidOperationException("EAW-H5056-AIR-024: the air-heating topology is typed but its source inputs are not closed.");

        if (air.Topology is H5057AirHeatingTopology.CentralMixedAir or H5057AirHeatingTopology.CentralRecirculation)
            throw new InvalidOperationException($"{MixedAirBlockerId}: H 5056-1 §11.2.1 states that the central mixed-air/recirculation calculation is not available; no outdoor-air formula is reused.");
        if (air.Topology is H5057AirHeatingTopology.CentralOutdoorAirDirect or H5057AirHeatingTopology.CentralOutdoorAirCombined)
            throw new InvalidOperationException($"{QcorrConflictBlockerId}: H 5056-1 Eq.(179)/(187)/(188) contains an unresolved Qcorr,h allocation conflict for direct/combined air heating. Production remains fail-closed pending NAQ-H5056-017.");
        if (hasFrost)
        {
            // Eq.(190)-(196) itself is implemented, but the duration source is not auto-derived.  Even
            // explicit frost energy enters Eq.(186) as a direct stage, so it crosses the same direct/
            // indirect allocation boundary while NAQ-H5056-017/018 are open.
            frost!.Validate();
            throw new InvalidOperationException($"{FrostRuntimeBlockerId}: frost-preheater Eq.(190)-(196) is implemented for explicit runtime/bin evidence, but production allocation through Eq.(185)-(188) remains source-open pending NAQ-H5056-017/018.");
        }

        var emission = new double[12];
        var distribution = new double[12];
        var transfer = new double[12];
        var losses = new double[12];
        var recoverable = new double[12];
        var indirect = new double[12];
        for (var m = 0; m < 12; m++)
        {
            emission[m] = H5056NormativeEquationKernel.Eq180AirHeatingEmissionLoss(qlh[m], air.EmissionEfficiency);
            distribution[m] = air.DistributionLossKind switch
            {
                H5057AirDistributionLossKind.InsideConditionedZone => H5056NormativeEquationKernel.Eq181AirDistributionLossInsideConditionedZone(),
                H5057AirDistributionLossKind.OutsideConditionedExactSurface => H5056NormativeEquationKernel.Eq182AirDistributionLossOutsideConditionedZone(
                    16.0, air.ExternalDuctSurfaceAreaSquareMetres!.Value,
                    GetMonth(rltZone.DailyRltRuntimeHours, m, nameof(rltZone.DailyRltRuntimeHours)),
                    GetMonth(rltZone.MonthlyUsageDays, m, nameof(rltZone.MonthlyUsageDays))),
                H5057AirDistributionLossKind.OutsideConditionedInsulatedDefault => H5056NormativeEquationKernel.Eq183AirDistributionLossDefault(qlh[m], 0.10),
                H5057AirDistributionLossKind.OutsideConditionedUnknownInsulationDefault => H5056NormativeEquationKernel.Eq183AirDistributionLossDefault(qlh[m], 0.20),
                _ => throw new ArgumentOutOfRangeException(nameof(air.DistributionLossKind))
            };
            transfer[m] = H5056NormativeEquationKernel.Eq184AirHeatingTransferLoss(qlh[m], air.TransferEfficiency);
            losses[m] = H5056NormativeEquationKernel.Eq179AirHeatingLoss(emission[m], distribution[m], transfer[m], qcorr[m]);
            // H 5056-1 Eq.(26): QLH,beh = QLH,WA + QLH,WV.
            recoverable[m] = emission[m] + distribution[m];
            // For the source-closed pure-indirect route Eq.(188) is evaluated literally; Eq.(179)
            // and Eq.(188) cancel Qcorr,h, avoiding any invented sign policy.
            indirect[m] = H5056NormativeEquationKernel.Eq188IndirectAirHeatingSupply(qlh[m], losses[m], qcorr[m], 0.0);
            if (indirect[m] < -1e-9)
                throw new InvalidOperationException("EAW-H5056-AIR-188: source-exact pure-indirect Eq.(188) produced negative prepared heat.");
        }

        return new H5056AirHeatingCalculation(
            qlh, qcorr,
            new MonthlyValues<EnergyKWh>(emission),
            new MonthlyValues<EnergyKWh>(distribution),
            new MonthlyValues<EnergyKWh>(transfer),
            new MonthlyValues<EnergyKWh>(losses),
            new MonthlyValues<EnergyKWh>(recoverable),
            MonthlyValues<EnergyKWh>.Zero,
            new MonthlyValues<EnergyKWh>(indirect),
            MonthlyValues<EnergyKWh>.Zero,
            !apEquivalentComparison && rltZone.SourceInputsClosed,
            apEquivalentComparison ? "REF11H-AP-INDIRECT-AIR-COMPARISON" : SourceExactIndirectProfileId,
            $"H 5056-1:2025-10 Eq.(26), Eq.(178)-(184), Eq.(188), pure central outdoor-air indirect topology. {air.SourceNote}" + (apEquivalentComparison ? " Source-open AP comparison only; no statutory admission." : ""));
    }

    public static MonthlyValues<EnergyKWh> CalculateFrostEvidence(H5057FrostProtectionDefinition definition)
    {
        definition.Validate();
        if (definition.ControlKind == H5057FrostPreheaterControlKind.None) return MonthlyValues<EnergyKWh>.Zero;
        var thetaMin = H5056NormativeEquationKernel.Eq190To191FrostMinimumSupplyTemperature(
            definition.FrostSpreadingKelvin, definition.HeatRecoveryEfficiencyOrFraction!.Value);
        var thetaNeVw = H5056NormativeEquationKernel.Eq195FrostDesignOutdoorTemperatureBeforeRecovery(
            definition.DesignOutdoorTemperatureCelsius!.Value, definition.GroundTemperatureCorrectionKelvin);
        var specific = H5056NormativeEquationKernel.Eq194SpecificFrostPreheaterPower(thetaMin, thetaNeVw);
        var power = H5056NormativeEquationKernel.Eq193FrostPreheaterPowerKilowatts(
            specific, definition.AirLeakageEfficiency!.Value, definition.VolumeFlowCubicMetresPerHour!.Value);
        var result = new double[12];
        if (definition.ControlKind == H5057FrostPreheaterControlKind.Uncontrolled)
        {
            // Explicit runtime is a source-bound evidence input. No automatic derivation from the
            // erroneous prose cross-reference is allowed.
            result[0] = H5056NormativeEquationKernel.Eq192UncontrolledFrostPreheaterEnergy(power, definition.ExplicitUncontrolledRuntimeHours!.Value);
        }
        else
        {
            for (var m = 0; m < 12; m++)
                result[m] = H5056NormativeEquationKernel.Eq196ControlledFrostPreheaterEnergy(
                    power, thetaMin, thetaNeVw,
                    definition.MonthlyControlledIntervals![m].Select(x => (x.OutdoorTemperatureCelsius, x.DurationHours)));
        }
        return new MonthlyValues<EnergyKWh>(result);
    }

    public static H5056AirHeatingCalculation Scale(H5056AirHeatingCalculation source, double factor)
    {
        if (!double.IsFinite(factor) || factor <= 0.0) throw new ArgumentOutOfRangeException(nameof(factor));
        MonthlyValues<EnergyKWh> S(MonthlyValues<EnergyKWh> x) => new(Enumerable.Range(0,12).Select(i => x[i] * factor));
        return source with
        {
            UsefulAirHeating = S(source.UsefulAirHeating),
            AirHeatingCorrection = S(source.AirHeatingCorrection),
            EmissionLoss = S(source.EmissionLoss),
            DistributionLoss = S(source.DistributionLoss),
            TransferLoss = S(source.TransferLoss),
            TotalLoss = S(source.TotalLoss),
            RecoverableLoss = S(source.RecoverableLoss),
            DirectSupply = S(source.DirectSupply),
            IndirectSupply = S(source.IndirectSupply),
            FrostProtectionElectricity = S(source.FrostProtectionElectricity)
        };
    }

    private static double GetMonth(IReadOnlyList<double> values, int month, string name)
    {
        if (values.Count != 12) throw new InvalidOperationException($"{name} requires exactly 12 values.");
        var value = values[month];
        if (!double.IsFinite(value) || value < 0.0) throw new InvalidOperationException($"{name}[{month}] is invalid.");
        return value;
    }
}

public sealed record H5056AirHeatingCalculation(
    MonthlyValues<EnergyKWh> UsefulAirHeating,
    MonthlyValues<EnergyKWh> AirHeatingCorrection,
    MonthlyValues<EnergyKWh> EmissionLoss,
    MonthlyValues<EnergyKWh> DistributionLoss,
    MonthlyValues<EnergyKWh> TransferLoss,
    MonthlyValues<EnergyKWh> TotalLoss,
    MonthlyValues<EnergyKWh> RecoverableLoss,
    MonthlyValues<EnergyKWh> DirectSupply,
    MonthlyValues<EnergyKWh> IndirectSupply,
    MonthlyValues<EnergyKWh> FrostProtectionElectricity,
    bool SourceClosed,
    string InterpretationProfileId,
    string Source)
{
    public static H5056AirHeatingCalculation Zero(string source) => new(
        MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero,
        MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero,
        MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero,
        MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero,
        true, "AT2025-H5056-AIR-NOT-APPLICABLE", source);
}
