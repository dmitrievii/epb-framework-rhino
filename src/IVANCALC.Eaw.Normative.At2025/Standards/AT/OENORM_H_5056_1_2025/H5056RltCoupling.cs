using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5057_1;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

public enum H5056HumidificationFinalEnergyCarrier
{
    Electricity,
    GaseousFossil,
    LiquidFossil,
    DistrictSteam,
}

public sealed record H5056HumidificationTable61Row(
    double ElectricalSpecificPowerWattsPerCubicMetrePerHour,
    double HumidificationFactor,
    string Source);

public sealed record H5056HumidificationTable62Row(
    double EndEnergyFactor,
    H5056HumidificationFinalEnergyCarrier Carrier,
    string Source);

/// <summary>
/// Physical monthly humidification energy: the same H5056 Eq.258/259/260
/// evaluation for every execution method. Admission and carrier posting are
/// the caller's responsibility. The process-flow vector is explicitly supplied
/// by the resolved operating policy; useful steam demand is not a pump runtime.
/// </summary>
public static class H5056HumidificationEnergy
{
    public static MonthlyValues<EnergyKWh> Evaporative(double effectiveVolume,
        IReadOnlyList<double> processFlow,IReadOnlyList<double> dailyRuntime,
        IReadOnlyList<double> usageDays,H5056HumidificationTable61Row row)
    {
        ArgumentNullException.ThrowIfNull(processFlow);
        ArgumentNullException.ThrowIfNull(dailyRuntime);
        ArgumentNullException.ThrowIfNull(usageDays);
        ArgumentNullException.ThrowIfNull(row);
        if(!double.IsFinite(effectiveVolume)||effectiveVolume<=0 ||
            processFlow.Count!=12||dailyRuntime.Count!=12||usageDays.Count!=12)
            throw new InvalidOperationException("EAW-H5056-HUM-058: Eq. (258) requires a positive effective volume and twelve monthly physical operating values.");
        var values=new double[12];
        for(var m=0;m<12;m++)
        {
            var n=RequireNonNegative(processFlow[m],"operating outside-air flow")/effectiveVolume;
            values[m]=H5056NormativeEquationKernel.Eq258EvaporativeHumidifierPumpEnergy(
                effectiveVolume,n,row.ElectricalSpecificPowerWattsPerCubicMetrePerHour,
                RequireNonNegative(dailyRuntime[m],"RLT daily runtime"),
                RequireNonNegative(usageDays[m],"RLT usage days"),row.HumidificationFactor);
        }
        return new(values);
    }

    public static MonthlyValues<EnergyKWh> Steam(MonthlyValues<EnergyKWh> useful,
        H5056HumidificationTable62Row row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return new(Enumerable.Range(0,12).Select(m=>
            H5056NormativeEquationKernel.SteamHumidificationFinalEnergy(useful[m],row.EndEnergyFactor)));
    }

    private static double RequireNonNegative(double value,string name)
    {
        if(!double.IsFinite(value)||value<0)throw new InvalidOperationException($"{name} must be finite and non-negative.");
        return value;
    }
}

/// <summary>Source-exact H 5056-1 Tables 61/62 defaults at the H 5057 → H 5056 boundary.</summary>
public static class H5056HumidificationCatalog
{
    public static H5056HumidificationTable61Row ResolveTable61(
        H5057EvaporativeHumidifierType type,
        H5057EvaporativeControlKind control,
        double humiditySetpointGramsPerKilogram)
    {
        var factor6 = 0.0;
        var factor8 = 0.0;
        double pel;
        switch (type, control)
        {
            case (H5057EvaporativeHumidifierType.ContactOrTrickle, H5057EvaporativeControlKind.Unregulated):
            case (H5057EvaporativeHumidifierType.ContactOrTrickle, H5057EvaporativeControlKind.ValveControlled):
                pel = 0.01; factor6 = 1.00; factor8 = 1.00; break;
            case (H5057EvaporativeHumidifierType.RecirculatingSpray, H5057EvaporativeControlKind.Unregulated):
            case (H5057EvaporativeHumidifierType.RecirculatingSpray, H5057EvaporativeControlKind.ValveControlled):
                pel = 0.20; factor6 = 1.00; factor8 = 1.00; break;
            case (H5057EvaporativeHumidifierType.RecirculatingSpray, H5057EvaporativeControlKind.Cycled):
                pel = 0.20; factor6 = 0.35; factor8 = 0.50; break;
            case (H5057EvaporativeHumidifierType.RecirculatingSpray, H5057EvaporativeControlKind.SpeedControlled):
                pel = 0.20; factor6 = 0.20; factor8 = 0.30; break;
            case (H5057EvaporativeHumidifierType.HighPressure, H5057EvaporativeControlKind.SpeedControlled):
                pel = 0.04; factor6 = 0.35; factor8 = 0.50; break;
            default:
                throw new InvalidOperationException($"EAW-H5056-HUM-061: Table 61 contains no source row for evaporative type '{type}' with control '{control}'. No interpolation or nearest-row fallback is permitted.");
        }

        double f = Math.Abs(humiditySetpointGramsPerKilogram - 6.0) <= 1e-9 ? factor6
            : Math.Abs(humiditySetpointGramsPerKilogram - 8.0) <= 1e-9 ? factor8
            : throw new InvalidOperationException($"EAW-H5056-HUM-061: Table 61 provides fBe only for 6 g/kg and 8 g/kg; received {humiditySetpointGramsPerKilogram:G17} g/kg. No interpolation is invented.");

        return new H5056HumidificationTable61Row(pel, f,
            $"ÖNORM H 5056-1:2025-10 Table 61 ({type}, {control}, {humiditySetpointGramsPerKilogram:G} g/kg)");
    }

    public static H5056HumidificationTable62Row ResolveTable62(H5057SteamHumidifierTechnology technology) => technology switch
    {
        H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance => new(1.16, H5056HumidificationFinalEnergyCarrier.Electricity, "ÖNORM H 5056-1:2025-10 Table 62 electric electrode/resistance"),
        H5057SteamHumidifierTechnology.GasRawWaterCondensingBased => new(1.51, H5056HumidificationFinalEnergyCarrier.GaseousFossil, "ÖNORM H 5056-1:2025-10 Table 62 gas-fired raw-water condensing-based"),
        H5057SteamHumidifierTechnology.OilRawWaterCondensingBased => new(1.45, H5056HumidificationFinalEnergyCarrier.LiquidFossil, "ÖNORM H 5056-1:2025-10 Table 62 oil-fired raw-water condensing-based"),
        H5057SteamHumidifierTechnology.DistrictSteamWithoutJacket => new(1.44, H5056HumidificationFinalEnergyCarrier.DistrictSteam, "ÖNORM H 5056-1:2025-10 Table 62 district steam without jacket heating"),
        H5057SteamHumidifierTechnology.DistrictSteamWithJacket => new(1.55, H5056HumidificationFinalEnergyCarrier.DistrictSteam, "ÖNORM H 5056-1:2025-10 Table 62 district steam with jacket heating"),
        _ => throw new ArgumentOutOfRangeException(nameof(technology), technology, null),
    };
}

/// <summary>
/// Typed H 5057 → H 5056 boundary. Air-heating arithmetic is already integrated pre-generator by
/// H5056AirHeatingCalculator. This post-system coupling transfers Eq. (244) fan electricity and
/// source-exact humidification final energy Eq. (258)-(260) without relying on QSt,RLT as a topology gate.
/// </summary>
public static class H5056RltCoupling
{
    public static H5056HeatingDhwResult Apply(
        H5056HeatingDhwResult heating,
        H5057RltResult? rlt,
        IReadOnlyList<H5057RltDefinition>? definitions = null)
        => Apply(heating,rlt,definitions,null);

    internal static H5056HeatingDhwResult Apply(H5056HeatingDhwResult heating,H5057RltResult? rlt,
        IReadOnlyList<H5057RltDefinition>? definitions,EawProject? installedProcess)
    {
        ArgumentNullException.ThrowIfNull(heating);
        if (rlt is null || rlt.Zones.Count == 0) return heating;

        definitions ??= Array.Empty<H5057RltDefinition>();
        var definitionsByVentilation = definitions.ToDictionary(x => x.VentilationId);
        var fanByZone = H5057CrossStandardTransfers.From(rlt).HeatingFanAuxiliaryToH5056.ToDictionary(x => x.ZoneId);
        var rltZoneByZone = rlt.Zones.ToDictionary(x => x.ZoneId);

        var zones = heating.Zones.Select(zone =>
        {
            fanByZone.TryGetValue(zone.ZoneId, out var fan);
            rltZoneByZone.TryGetValue(zone.ZoneId, out var rltZone);
            H5057RltDefinition? definition = null;
            if (rltZone is not null) definitionsByVentilation.TryGetValue(rltZone.VentilationId, out definition);

            var humidifierKind = definition?.HumidifierKind ?? H5057HumidifierKind.None;
            var active = (fan?.Energy.AnnualSum ?? 0.0) > 0.0 || humidifierKind != H5057HumidifierKind.None;
            if (!active) return zone;

            if (rltZone is null)
                throw new InvalidOperationException($"EAW-H5057-XSTD-015: H 5057 result for zone '{zone.ZoneId.Value}' is missing at the H 5056 transfer boundary.");
            if (definition is null)
                throw new InvalidOperationException($"EAW-H5056-RLT-001: H 5057 definition is missing for zone '{zone.ZoneId.Value}'.");

            // Phase 6.8: downstream eligibility is quantity-specific.  The complete H 5057 zone
            // can remain source-open for the site-climate air-renewal useful-energy branch while
            // Eq. (244) fan electricity is already fully determined by the typed RLT definition,
            // source-closed H 5056 dHeiz schedule, volume flow and operating time.  Rejecting the
            // fan transfer merely because an unrelated site-climate degree-hour branch is open made
            // every mechanical-ventilation Real_SK calculation fail with XSTD-015.
            var periodClosed = rlt.OperatingPeriods.FirstOrDefault(x => x.ZoneId == zone.ZoneId)?.SourceInputsClosed == true;
            var fanTransferClosed = definition.SourceInputsClosed && periodClosed && rltZone.ResidentialHeatingFanSourceClosed != false;
            if (fan is not null && fan.Energy.AnnualSum > 0.0 && !fanTransferClosed)
                throw new InvalidOperationException($"EAW-H5057-XSTD-015: H 5057 fan electricity for zone '{zone.ZoneId.Value}' is downstream-ineligible because its typed definition or H 5056 dHeiz operating-period boundary is source-open.");

            // Humidification remains stricter. Steam humidification consumes the H 5057 useful
            // humidification result and therefore requires the complete upstream process branch.
            // Evaporative Eq. (258) uses only source-closed flow/runtime/use-day quantities and may
            // execute independently of an unrelated site-climate sensible-energy closure gap.
            var humidifier = definition.Humidifier ?? H5057HumidifierDefinition.None;
            if (humidifier.Kind == H5057HumidifierKind.Steam && (!rlt.SourceSurfaceClosed || !rltZone.SourceInputsClosed))
                throw new InvalidOperationException($"EAW-H5057-XSTD-015: source-open H 5057 steam-humidification result for zone '{zone.ZoneId.Value}' is downstream-ineligible for H 5056 Eq. (259).");
            if (humidifier.Kind == H5057HumidifierKind.Evaporative && !fanTransferClosed)
                throw new InvalidOperationException($"EAW-H5057-XSTD-015: H 5057 flow/runtime quantities for evaporative humidification in zone '{zone.ZoneId.Value}' are source-open.");

            var ledger = zone.Ledger;
            var qheb = zone.HeatingEnergyDemandKilowattHours;
            var hteb = zone.HeatingTechnologyEnergyDemandKilowattHours;
            var note = zone.CoverageNote;

            if (fan is not null && fan.Energy.AnnualSum > 0.0)
            {
                if (ledger.VentilationFanAuxiliaryElectricity.AnnualSum > 1e-12)
                    throw new InvalidOperationException("EAW-H5056-RLT-244: fan energy already posted; duplicate Eq. (244) transfer refused.");
                // H 5056-1 Eq. (244): Q_H,WV,HE,LH = Q_LF,h. Auxiliary energy is part of Qges,HE.
                ledger = ledger with
                {
                    AuxiliaryEnergyHeating = Sum(ledger.AuxiliaryEnergyHeating, fan.Energy),
                    VentilationFanAuxiliaryElectricity = Sum(ledger.VentilationFanAuxiliaryElectricity, fan.Energy),
                };
                qheb = Sum(qheb, fan.Energy);
                hteb = Sum(hteb, fan.Energy);
                note += " H 5057 QLF,h transferred once as auxiliary electricity through H 5056 Eq. (244).";
            }

            if (definition.AirHeating is not null && definition.AirHeating.Topology != H5057AirHeatingTopology.None)
                note += " H 5056 §11 air-heating quantities were integrated pre-generator by H5056AirHeatingCalculator; no post-system duplicate is added.";

            humidifier.Validate();
            if (humidifier.Kind != H5057HumidifierKind.None)
            {
                if (!humidifier.SourceInputsClosed)
                    throw new InvalidOperationException($"EAW-H5056-HUM-053: humidifier source row is not closed for zone '{zone.ZoneId.Value}'.");

                switch (humidifier.Kind)
                {
                    case H5057HumidifierKind.Evaporative:
                    {
                        if (rltZone.EffectiveAirVolumeCubicMetres <= 0.0)
                            throw new InvalidOperationException($"EAW-H5056-HUM-058: Eq. (258) requires a positive effective air volume for zone '{zone.ZoneId.Value}'.");
                        if (rltZone.HeatingOperatingVolumeFlowCubicMetresPerHour.Count != 12 || rltZone.DailyRltRuntimeHours.Count != 12 || rltZone.MonthlyUsageDays.Count != 12)
                            throw new InvalidOperationException($"EAW-H5056-HUM-058: Eq. (258) requires 12 monthly H 5057 airflow/runtime/use-day values for zone '{zone.ZoneId.Value}'.");

                        var row = H5056HumidificationCatalog.ResolveTable61(
                            humidifier.EvaporativeType!.Value,
                            humidifier.EvaporativeControl!.Value,
                            humidifier.HumiditySetpointGramsPerKilogram!.Value);
                        // Eq.258/260 already accounts for humidifier duty via Table 61.
                        // A full-process CAV operates on ordinary use days even when the
                        // heating coil is off. Night purge is a separate fan duty.
                        IReadOnlyList<double> flow=rltZone.HeatingOperatingVolumeFlowCubicMetresPerHour;
                        var fullProcess=installedProcess is not null &&
                            definition is {SystemKind:H5057SystemKind.ConstantVolumeProcess,
                                Conditioning:H5057ConditioningKind.HeatingHumidificationCooling,
                                SharedFanOwner:null,Humidifier:{SourceInputsClosed:true}};
                        if(fullProcess)
                        {
                            var air=installedProcess!.VentilationDefinitions.Single(v=>v.Id==definition.VentilationId);
                            var rate=definition.MaximumVolumeFlowCubicMetresPerHour??air.MechanicalAirFlowCubicMetresPerHour;
                            if(!air.ZoneIds.SequenceEqual(new[]{zone.ZoneId})||rate is not double q||!double.IsFinite(q)||q<=0)
                                throw new InvalidOperationException("Eq.258 requires a unique installed CAV flow.");
                            flow=Enumerable.Repeat(q,12).ToArray();
                        }
                        var final = H5056HumidificationEnergy.Evaporative(rltZone.EffectiveAirVolumeCubicMetres,
                            flow,rltZone.DailyRltRuntimeHours,rltZone.MonthlyUsageDays,row);
                        ledger = ledger with
                        {
                            HumidificationFinalEnergy = Sum(ledger.HumidificationFinalEnergy, final),
                            HumidificationFinalEnergyElectricity = Sum(ledger.HumidificationFinalEnergyElectricity, final),
                            HumidificationSourceClosed = true,
                            HumidificationSourceNote = row.Source + "; Eq. (258)/(260)" + (fullProcess?" installed CAV usage calendar":"")
                        };
                        note += " Evaporative humidification final energy calculated independently of QSt,RLT by H 5056 Eq. (258)/(260) and Table 61.";
                        break;
                    }
                    case H5057HumidifierKind.Steam:
                    {
                        if (humidifier.SteamTechnology is null)
                            throw new InvalidOperationException($"EAW-H5056-HUM-052: steam humidifier technology is absent for zone '{zone.ZoneId.Value}'.");
                        var row = H5056HumidificationCatalog.ResolveTable62(humidifier.SteamTechnology.Value);
                        var final = H5056HumidificationEnergy.Steam(rltZone.UsefulHumidification,row);
                        ledger = ledger with
                        {
                            HumidificationFinalEnergy = Sum(ledger.HumidificationFinalEnergy, final),
                            HumidificationFinalEnergyElectricity = row.Carrier == H5056HumidificationFinalEnergyCarrier.Electricity ? Sum(ledger.HumidificationFinalEnergyElectricity, final) : ledger.HumidificationFinalEnergyElectricity,
                            HumidificationFinalEnergyGaseousFossil = row.Carrier == H5056HumidificationFinalEnergyCarrier.GaseousFossil ? Sum(ledger.HumidificationFinalEnergyGaseousFossil, final) : ledger.HumidificationFinalEnergyGaseousFossil,
                            HumidificationFinalEnergyLiquidFossil = row.Carrier == H5056HumidificationFinalEnergyCarrier.LiquidFossil ? Sum(ledger.HumidificationFinalEnergyLiquidFossil, final) : ledger.HumidificationFinalEnergyLiquidFossil,
                            HumidificationFinalEnergyDistrictSteam = row.Carrier == H5056HumidificationFinalEnergyCarrier.DistrictSteam ? Sum(ledger.HumidificationFinalEnergyDistrictSteam, final) : ledger.HumidificationFinalEnergyDistrictSteam,
                            HumidificationSourceClosed = true,
                            HumidificationSourceNote = row.Source + "; Eq. (259)"
                        };
                        note += $" Steam humidification converted by H 5056 Eq. (259) and Table 62 ({humidifier.SteamTechnology}, factor {row.EndEnergyFactor:G}, carrier {row.Carrier}).";
                        break;
                    }
                    default:
                        throw new ArgumentOutOfRangeException(nameof(humidifier.Kind), humidifier.Kind, null);
                }
            }

            return zone with
            {
                HeatingEnergyDemandKilowattHours = qheb,
                HeatingTechnologyEnergyDemandKilowattHours = hteb,
                Ledger = ledger,
                CoverageNote = note
            };
        }).ToArray();
        return heating with { Zones = zones };
    }

    private static MonthlyValues<EnergyKWh> Sum(MonthlyValues<EnergyKWh> a, MonthlyValues<EnergyKWh> b) =>
        new(Enumerable.Range(0, 12).Select(i => a[i] + b[i]));
}
