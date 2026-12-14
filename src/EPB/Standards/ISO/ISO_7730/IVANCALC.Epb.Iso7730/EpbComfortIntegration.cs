using System;

namespace Ivancalc.Epb.Iso7730;

/// <summary>Compatibility entry point for ISO 7730 using ONLY the MRT already
/// calculated by the active EPB thermal solver. WP-01.3 R2 deliberately removes
/// the WP-01.1 fourth-power surface-area approximation; view-factor MRT is a
/// future method under GAP-7730-MRT-001, not a selectable runtime algorithm.</summary>
public static class EpbComfortIntegration
{
    public static HourlyComfortResult EvaluateSolvedZoneHour(
        ExistingMrtComfort.SolvedZoneHour solved,
        ExistingMrtComfort.OccupantHour occupant,
        bool allowLegacy13790Proxy = false)
        => ExistingMrtComfort.Calculate(solved,occupant,allowLegacy13790Proxy);
}
