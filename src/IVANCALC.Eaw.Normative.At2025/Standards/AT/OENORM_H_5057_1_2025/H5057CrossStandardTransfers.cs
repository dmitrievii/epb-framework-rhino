using IVANCALC.Eaw.Core.Calculation;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5057_1;

/// <summary>Typed H 5057 hand-offs. This is an energy-level boundary, not an alternative calculator.</summary>
public sealed record H5057CrossStandardTransfers(
    IReadOnlyList<MonthlyEnergyTransfer<UsefulEnergyLevel>> HeatingConditioningToH5056,
    IReadOnlyList<MonthlyEnergyTransfer<UsefulEnergyLevel>> AirHeatingDemandCorrectionToH5056,
    IReadOnlyList<MonthlyEnergyTransfer<UsefulEnergyLevel>> CoolingConditioningToH5058,
    IReadOnlyList<MonthlyEnergyTransfer<UsefulEnergyLevel>> HumidificationUsefulToH5056,
    IReadOnlyList<MonthlyEnergyTransfer<AuxiliaryElectricityLevel>> HeatingFanAuxiliaryToH5056,
    IReadOnlyList<MonthlyEnergyTransfer<AuxiliaryElectricityLevel>> CoolingFanAuxiliaryToH5058)
{
    public static H5057CrossStandardTransfers From(H5057RltResult? result)
    {
        if (result is null) return new([], [], [], [], [], []);
        return new(
            result.Zones.Select(z => Useful(z, z.UsefulHeatingConditioning, "H 5056-1", "QH,RLT,SO", "AT25-X-004", "H5057→H5056 useful air-conditioning heat")).ToArray(),
            result.Zones.Select(z => Useful(z, z.AirHeatingDemandCorrection, "H 5056-1", "Qcorr,h", "AT2025-H5057-H5056-QCORR-TYPED-BOUNDARY", "H5057→H5056 air-heating demand correction; arithmetic deferred to Phase 5.6")).ToArray(),
            result.Zones.Select(z => Useful(z, z.UsefulCoolingConditioning, "H 5058-1", "QC,RLT,SO", "AT2025-H5057-H5058-TYPED-BOUNDARY", "H5057→H5058 useful RLT cooling")).ToArray(),
            result.Zones.Select(z => Useful(z, z.UsefulHumidification, "H 5056-1", "QSt,RLT", "AT25-X-004", "H5057→H5056 useful humidification")).ToArray(),
            result.Zones.Select(z => Auxiliary(z, z.FanFinalEnergyHeating, "H 5056-1", "QLF,h", "AT25-X-004", "H5057→H5056 heating-side fan auxiliary")).ToArray(),
            result.Zones.Select(z => Auxiliary(z, z.FanFinalEnergyCooling, "H 5058-1", "QLF,c", "AT2025-H5057-H5058-TYPED-BOUNDARY", "H5057→H5058 cooling-side fan auxiliary")).ToArray());
    }

    private static MonthlyEnergyTransfer<UsefulEnergyLevel> Useful(H5057ZoneResult z, MonthlyValues<EnergyKWh> energy, string target, string symbol, string policy, string sourceId) =>
        new MonthlyEnergyTransfer<UsefulEnergyLevel>(z.ZoneId, energy, "H 5057-1:2025", target, symbol, policy, sourceId).Validate();

    private static MonthlyEnergyTransfer<AuxiliaryElectricityLevel> Auxiliary(H5057ZoneResult z, MonthlyValues<EnergyKWh> energy, string target, string symbol, string policy, string sourceId) =>
        new MonthlyEnergyTransfer<AuxiliaryElectricityLevel>(z.ZoneId, energy, "H 5057-1:2025", target, symbol, policy, sourceId).Validate();
}
