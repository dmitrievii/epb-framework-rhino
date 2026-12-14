"""ISO 13790:2008 Clause 11 solar heat gains.

This module implements the equation-level content of Clause 11 in an
explicit, audit-friendly form.

Implemented source references
-----------------------------
- Clause 11.1, Table 7: calculation procedure for solar heat gains by
  method type.
- Clause 11.2.1, Eq. (40): monthly/seasonal overall solar heat gains.
- Clause 11.2.2, Eq. (41): simple-hourly overall solar heat-gain flow rate.
- Clause 11.2.2, Eq. (42): simple-hourly alternative time-average flow rate.
- Clause 11.3.2, Eq. (43): solar heat-flow rate per building element.
- Clause 11.3.3, Eq. (44): effective collecting area of glazed elements.
- Clause 11.3.4, Eq. (45): effective collecting area of opaque elements.
- Clause 11.3.5, Eq. (46): extra heat flow by thermal radiation to the sky.
- Clause 11.4.2, Eq. (47): corrected g-value for non-scattering glazing.
- Clause 11.4.2, Eq. (48): weighted g-value for scattering glazing/shading.
- Clause 11.4.3, Eq. (49): movable shading reduction factor.
- Clause 11.4.4, Eq. (50): external shading reduction factor.
- Clause 11.4.6, Eq. (51): external radiative heat transfer coefficient.

Notes
-----
Clause 11 delegates several input quantities to national values, Annex F,
Annex G, ISO 10077-1, ISO 6946, ISO 13789 and glazing/shading standards.
The functions below implement the arithmetic explicitly present in ISO 13790
Clause 11 and keep climate, shading and material inputs explicit.
"""
from __future__ import annotations

from dataclasses import dataclass
from math import isfinite
from typing import Iterable, Literal, Mapping, Sequence

CalculationMethod = Literal["seasonal_or_monthly", "simple_hourly", "detailed_simulation"]
SolarElementType = Literal["glazed", "opaque", "sunspace", "special", "other"]

STEFAN_BOLTZMANN_W_M2K4 = 5.67e-8


class ISO13790SolarGainsValueError(ValueError):
    """Raised when a Clause 11 solar-gain input is outside its valid domain."""


def _finite(name: str, value: float) -> float:
    value = float(value)
    if not isfinite(value):
        raise ISO13790SolarGainsValueError(f"{name} must be finite, got {value!r}")
    return value


def _non_negative(name: str, value: float) -> float:
    value = _finite(name, value)
    if value < 0.0:
        raise ISO13790SolarGainsValueError(f"{name} must be >= 0, got {value!r}")
    return value


def _fraction(name: str, value: float) -> float:
    value = _finite(name, value)
    if not 0.0 <= value <= 1.0:
        raise ISO13790SolarGainsValueError(f"{name} must be in [0, 1], got {value!r}")
    return value


def _positive(name: str, value: float) -> float:
    value = _finite(name, value)
    if value <= 0.0:
        raise ISO13790SolarGainsValueError(f"{name} must be > 0, got {value!r}")
    return value


@dataclass(frozen=True)
class SolarHeatSource:
    """Solar heat-flow source in the considered building zone.

    Units:
    - heat_flow_rate_w: W

    Negative values are accepted because Eq. (43) can return a negative net
    value when the sky-radiation correction exceeds the absorbed/transmitted
    solar term.
    """

    heat_flow_rate_w: float
    element_type: SolarElementType = "other"
    name: str = "solar_source"

    def value_w(self) -> float:
        return _finite("heat_flow_rate_w", self.heat_flow_rate_w)


@dataclass(frozen=True)
class AdjacentUnconditionedSolarHeatSource:
    """Solar source located in an adjacent unconditioned space.

    Units:
    - heat_flow_rate_w: W
    - b_tr: dimensionless adjustment factor from ISO 13789
    - distribution_factor: explicit pre-split factor for sources adjacent to
      more than one conditioned zone. Clause 11.2.1 says these gains are split
      weighted by conditioned-zone floor area.
    """

    heat_flow_rate_w: float
    b_tr: float
    distribution_factor: float = 1.0
    element_type: SolarElementType = "other"
    name: str = "adjacent_unconditioned_solar_source"

    def effective_value_w(self) -> float:
        phi = _finite("heat_flow_rate_w", self.heat_flow_rate_w)
        b = _fraction("b_tr", self.b_tr)
        f = _non_negative("distribution_factor", self.distribution_factor)
        return (1.0 - b) * f * phi


@dataclass(frozen=True)
class SolarBuildingElement:
    """Building element for Eq. (43) solar heat-flow calculation."""

    effective_collecting_area_m2: float
    solar_irradiance_w_m2: float
    shading_reduction_external: float = 1.0
    sky_form_factor: float = 0.0
    sky_radiation_heat_flow_w: float = 0.0
    element_type: SolarElementType = "other"
    name: str = "solar_element"

    def heat_flow_w(self) -> float:
        return eq_43_solar_heat_flow_element_w(
            shading_reduction_external=self.shading_reduction_external,
            effective_collecting_area_m2=self.effective_collecting_area_m2,
            solar_irradiance_w_m2=self.solar_irradiance_w_m2,
            sky_form_factor=self.sky_form_factor,
            sky_radiation_heat_flow_w=self.sky_radiation_heat_flow_w,
        )


TABLE_7_SOLAR_HEAT_GAINS_PROCEDURE: Mapping[CalculationMethod, Mapping[str, str]] = {
    "seasonal_or_monthly": {
        "overall_solar_heat_gains": "11.2",
        "solar_heat_gain_elements": "11.3",
        "input_data_and_boundary_conditions": "11.4",
    },
    "simple_hourly": {
        "overall_solar_heat_gains": "11.2",
        "solar_heat_gain_elements": "11.3",
        "input_data_and_boundary_conditions": "11.4",
    },
    "detailed_simulation": {
        "overall_solar_heat_gains": "not_applicable",
        "solar_heat_gain_elements": "not_applicable",
        "input_data_and_boundary_conditions": "11.4",
    },
}


def _sum_solar_sources_w(sources: Iterable[SolarHeatSource | SolarBuildingElement | float]) -> float:
    total = 0.0
    for i, source in enumerate(sources):
        if isinstance(source, SolarHeatSource):
            total += source.value_w()
        elif isinstance(source, SolarBuildingElement):
            total += source.heat_flow_w()
        else:
            total += _finite(f"solar_sources[{i}]", source)
    return total


def _sum_adjacent_sources_w(sources: Iterable[AdjacentUnconditionedSolarHeatSource]) -> float:
    return sum(source.effective_value_w() for source in sources)


def eq_40_solar_heat_gains_monthly_or_seasonal_mj(
    solar_sources_w: Sequence[SolarHeatSource | SolarBuildingElement | float] = (),
    adjacent_unconditioned_sources: Sequence[AdjacentUnconditionedSolarHeatSource] = (),
    duration_megaseconds: float = 0.0,
) -> float:
    """ISO 13790:2008 Eq. (40), Clause 11.2.1.

    Monthly/seasonal heat gains from solar sources in the considered building
    zone.

    Units:
    - solar_sources_w: W, time-average values Phi_sol,mn,k
    - adjacent_unconditioned_sources: W with b_tr,l factors
    - duration_megaseconds: Ms
    - return: MJ

    The numeric conversion is implicit: W * megasecond = MJ.
    """

    t_ms = _non_negative("duration_megaseconds", duration_megaseconds)
    phi_total_w = _sum_solar_sources_w(solar_sources_w) + _sum_adjacent_sources_w(adjacent_unconditioned_sources)
    return phi_total_w * t_ms


def eq_40_solar_heat_gains_monthly_or_seasonal_kwh_from_hours(
    solar_sources_w: Sequence[SolarHeatSource | SolarBuildingElement | float] = (),
    adjacent_unconditioned_sources: Sequence[AdjacentUnconditionedSolarHeatSource] = (),
    duration_hours: float = 0.0,
) -> float:
    """Convenience wrapper for Eq. (40) returning kWh from an hourly duration."""

    hours = _non_negative("duration_hours", duration_hours)
    phi_total_w = _sum_solar_sources_w(solar_sources_w) + _sum_adjacent_sources_w(adjacent_unconditioned_sources)
    return phi_total_w * hours / 1000.0


def eq_41_solar_heat_flow_simple_hourly_w(
    solar_sources_w: Sequence[SolarHeatSource | SolarBuildingElement | float] = (),
    adjacent_unconditioned_sources: Sequence[AdjacentUnconditionedSolarHeatSource] = (),
) -> float:
    """ISO 13790:2008 Eq. (41), Clause 11.2.2.

    Sum of hourly heat-flow rates from solar heat sources in the considered
    building zone.

    Units:
    - solar_sources_w: W, hourly Phi_sol,k values
    - adjacent_unconditioned_sources: W with b_tr,l factors
    - return: W
    """

    return _sum_solar_sources_w(solar_sources_w) + _sum_adjacent_sources_w(adjacent_unconditioned_sources)


def eq_42_solar_heat_flow_simple_hourly_from_average_w(
    solar_sources_w: Sequence[SolarHeatSource | SolarBuildingElement | float] = (),
    adjacent_unconditioned_sources: Sequence[AdjacentUnconditionedSolarHeatSource] = (),
) -> float:
    """ISO 13790:2008 Eq. (42), Clause 11.2.2.

    National-choice alternative for the simple hourly method using time-average
    solar heat-flow rates over a given period.
    """

    return _sum_solar_sources_w(solar_sources_w) + _sum_adjacent_sources_w(adjacent_unconditioned_sources)


def eq_43_solar_heat_flow_element_w(
    shading_reduction_external: float,
    effective_collecting_area_m2: float,
    solar_irradiance_w_m2: float,
    sky_form_factor: float = 0.0,
    sky_radiation_heat_flow_w: float = 0.0,
) -> float:
    """ISO 13790:2008 Eq. (43), Clause 11.3.2.

    Heat flow by solar gains through one building element.

    Units:
    - shading_reduction_external: dimensionless F_sh,ob,k
    - effective_collecting_area_m2: m2
    - solar_irradiance_w_m2: W/m2
    - sky_form_factor: dimensionless F_r,k
    - sky_radiation_heat_flow_w: W
    - return: W
    """

    f_sh = _fraction("shading_reduction_external", shading_reduction_external)
    a_sol = _non_negative("effective_collecting_area_m2", effective_collecting_area_m2)
    i_sol = _non_negative("solar_irradiance_w_m2", solar_irradiance_w_m2)
    f_r = _fraction("sky_form_factor", sky_form_factor)
    phi_r = _finite("sky_radiation_heat_flow_w", sky_radiation_heat_flow_w)
    return f_sh * a_sol * i_sol - f_r * phi_r


def eq_44_effective_collecting_area_glazed_m2(
    shading_reduction_movable: float,
    total_solar_energy_transmittance: float,
    frame_area_fraction: float,
    projected_window_area_m2: float,
) -> float:
    """ISO 13790:2008 Eq. (44), Clause 11.3.3.

    Effective solar collecting area of a glazed envelope element.
    """

    f_sh_gl = _fraction("shading_reduction_movable", shading_reduction_movable)
    g_gl = _fraction("total_solar_energy_transmittance", total_solar_energy_transmittance)
    f_f = _fraction("frame_area_fraction", frame_area_fraction)
    area = _non_negative("projected_window_area_m2", projected_window_area_m2)
    return f_sh_gl * g_gl * (1.0 - f_f) * area


def eq_45_effective_collecting_area_opaque_m2(
    solar_absorption_coefficient: float,
    external_surface_resistance_m2k_w: float,
    thermal_transmittance_w_m2k: float,
    projected_area_m2: float,
) -> float:
    """ISO 13790:2008 Eq. (45), Clause 11.3.4.

    Effective solar collecting area of an opaque building-envelope part.
    """

    alpha = _fraction("solar_absorption_coefficient", solar_absorption_coefficient)
    r_se = _non_negative("external_surface_resistance_m2k_w", external_surface_resistance_m2k_w)
    u = _non_negative("thermal_transmittance_w_m2k", thermal_transmittance_w_m2k)
    area = _non_negative("projected_area_m2", projected_area_m2)
    return alpha * r_se * u * area


def eq_46_thermal_radiation_to_sky_w(
    external_surface_resistance_m2k_w: float,
    thermal_transmittance_w_m2k: float,
    projected_area_m2: float,
    external_radiative_heat_transfer_coefficient_w_m2k: float,
    delta_theta_external_air_sky_k: float,
) -> float:
    """ISO 13790:2008 Eq. (46), Clause 11.3.5.

    Extra heat flow due to thermal radiation to the sky for one envelope
    element. The temperature difference can be supplied in K or degC difference.
    """

    r_se = _non_negative("external_surface_resistance_m2k_w", external_surface_resistance_m2k_w)
    u = _non_negative("thermal_transmittance_w_m2k", thermal_transmittance_w_m2k)
    area = _non_negative("projected_area_m2", projected_area_m2)
    h_r = _non_negative("external_radiative_heat_transfer_coefficient_w_m2k", external_radiative_heat_transfer_coefficient_w_m2k)
    dtheta = _finite("delta_theta_external_air_sky_k", delta_theta_external_air_sky_k)
    return r_se * u * area * h_r * dtheta


def eq_47_total_solar_transmittance_non_scattering(
    correction_factor: float,
    normal_incidence_transmittance: float,
) -> float:
    """ISO 13790:2008 Eq. (47), Clause 11.4.2.

    Time-averaged g-value for non-scattering glazing.
    """

    f_w = _fraction("correction_factor", correction_factor)
    g_n = _fraction("normal_incidence_transmittance", normal_incidence_transmittance)
    return f_w * g_n


def eq_48_total_solar_transmittance_weighted(
    weighting_factor: float,
    transmittance_representative_altitude: float,
    transmittance_diffuse: float,
) -> float:
    """ISO 13790:2008 Eq. (48), Clause 11.4.2.

    Time-averaged total solar energy transmittance for scattering glazing or
    solar shading provisions using a weighted sum.
    """

    a_gl = _fraction("weighting_factor", weighting_factor)
    g_alt = _fraction("transmittance_representative_altitude", transmittance_representative_altitude)
    g_dif = _fraction("transmittance_diffuse", transmittance_diffuse)
    return a_gl * g_alt + (1.0 - a_gl) * g_dif


def eq_49_movable_shading_reduction_factor(
    fraction_time_shading_in_use: float,
    g_value_without_shading: float,
    g_value_with_shading: float,
) -> float:
    """ISO 13790:2008 Eq. (49), Clause 11.4.3.1.

    Shading reduction factor for movable shading provisions in the monthly or
    seasonal method.
    """

    f = _fraction("fraction_time_shading_in_use", fraction_time_shading_in_use)
    g_without = _positive("g_value_without_shading", g_value_without_shading)
    g_with = _fraction("g_value_with_shading", g_value_with_shading)
    return ((1.0 - f) * g_without + f * g_with) / g_without


def eq_50_external_shading_reduction_factor(
    average_irradiance_shaded_w_m2: float,
    average_irradiance_unshaded_w_m2: float,
) -> float:
    """ISO 13790:2008 Eq. (50), Clause 11.4.4.1.

    External shading reduction factor from the ratio of shaded to unshaded
    average irradiance on the collecting plane.
    """

    i_shaded = _non_negative("average_irradiance_shaded_w_m2", average_irradiance_shaded_w_m2)
    i_unshaded = _positive("average_irradiance_unshaded_w_m2", average_irradiance_unshaded_w_m2)
    f = i_shaded / i_unshaded
    if f > 1.0 + 1e-12:
        raise ISO13790SolarGainsValueError(
            "average_irradiance_shaded_w_m2 must not exceed average_irradiance_unshaded_w_m2 "
            f"for a reduction factor, got {i_shaded} > {i_unshaded}"
        )
    return min(1.0, f)


def eq_51_external_radiative_heat_transfer_coefficient_w_m2k(
    emissivity: float,
    average_surface_sky_temperature_deg_c: float,
    stefan_boltzmann_w_m2k4: float = STEFAN_BOLTZMANN_W_M2K4,
) -> float:
    """ISO 13790:2008 Eq. (51), Clause 11.4.6.

    Approximation of external radiative heat transfer coefficient.
    """

    eps = _fraction("emissivity", emissivity)
    sigma = _positive("stefan_boltzmann_w_m2k4", stefan_boltzmann_w_m2k4)
    theta_k = _finite("average_surface_sky_temperature_deg_c", average_surface_sky_temperature_deg_c) + 273.0
    if theta_k <= 0.0:
        raise ISO13790SolarGainsValueError("average absolute temperature must be > 0 K")
    return 4.0 * eps * sigma * theta_k**3


def approximate_external_radiative_heat_transfer_coefficient_w_m2k(emissivity: float) -> float:
    """Clause 11.4.6 first-approximation helper: h_r = 5 * epsilon.

    This is not a numbered equation in the audit inventory, but it is explicitly
    stated in Clause 11.4.6.
    """

    return 5.0 * _fraction("emissivity", emissivity)


def distribute_unconditioned_solar_source_by_floor_area(
    source_heat_flow_rate_w: float,
    conditioned_zone_floor_areas_m2: Sequence[float],
) -> tuple[float, ...]:
    """Allocate an adjacent unconditioned-space solar source by floor area.

    Clause 11.2.1 states that, when an adjacent unconditioned space is adjacent
    to more than one conditioned zone, the solar heat-flow rate shall be divided
    between conditioned zones weighted by their floor areas as determined in 6.4.
    """

    phi = _finite("source_heat_flow_rate_w", source_heat_flow_rate_w)
    if not conditioned_zone_floor_areas_m2:
        raise ISO13790SolarGainsValueError("conditioned_zone_floor_areas_m2 must not be empty")
    areas = [_non_negative(f"conditioned_zone_floor_areas_m2[{i}]", a) for i, a in enumerate(conditioned_zone_floor_areas_m2)]
    area_total = sum(areas)
    if area_total <= 0.0:
        raise ISO13790SolarGainsValueError("sum of conditioned_zone_floor_areas_m2 must be > 0")
    return tuple(phi * a / area_total for a in areas)


def calculate_solar_gain_element_bundle(
    *,
    element_type: SolarElementType,
    effective_collecting_area_m2: float,
    solar_irradiance_w_m2: float,
    shading_reduction_external: float = 1.0,
    sky_form_factor: float = 0.0,
    sky_radiation_heat_flow_w: float = 0.0,
) -> dict[str, float | str]:
    """Audit-friendly bundle for Eq. (43) element heat-flow calculation."""

    phi = eq_43_solar_heat_flow_element_w(
        shading_reduction_external=shading_reduction_external,
        effective_collecting_area_m2=effective_collecting_area_m2,
        solar_irradiance_w_m2=solar_irradiance_w_m2,
        sky_form_factor=sky_form_factor,
        sky_radiation_heat_flow_w=sky_radiation_heat_flow_w,
    )
    return {
        "element_type": element_type,
        "A_sol_m2": effective_collecting_area_m2,
        "I_sol_W_m2": solar_irradiance_w_m2,
        "F_sh_ob": shading_reduction_external,
        "F_r": sky_form_factor,
        "Phi_r_W": sky_radiation_heat_flow_w,
        "Phi_sol_W": phi,
    }


def calculate_monthly_or_seasonal_solar_gains_bundle(
    solar_sources_w: Sequence[SolarHeatSource | SolarBuildingElement | float] = (),
    adjacent_unconditioned_sources: Sequence[AdjacentUnconditionedSolarHeatSource] = (),
    duration_megaseconds: float = 0.0,
) -> dict[str, float]:
    """Audit-friendly bundle for Clause 11 monthly/seasonal calculations."""

    phi_direct = _sum_solar_sources_w(solar_sources_w)
    phi_adjacent = _sum_adjacent_sources_w(adjacent_unconditioned_sources)
    return {
        "Phi_sol_direct_W": phi_direct,
        "Phi_sol_adjacent_effective_W": phi_adjacent,
        "Phi_sol_total_W": phi_direct + phi_adjacent,
        "Q_sol_MJ": eq_40_solar_heat_gains_monthly_or_seasonal_mj(
            solar_sources_w=solar_sources_w,
            adjacent_unconditioned_sources=adjacent_unconditioned_sources,
            duration_megaseconds=duration_megaseconds,
        ),
    }


IMPLEMENTED_CLAUSE_11_EQUATION_IDS = {
    "EQ_40", "EQ_41", "EQ_42", "EQ_43", "EQ_44", "EQ_45",
    "EQ_46", "EQ_47", "EQ_48", "EQ_49", "EQ_50", "EQ_51",
}
IMPLEMENTED_CLAUSE_11_TABLE_IDS = {"TBL_7"}


def run_clause_11_self_checks() -> dict[str, object]:
    """Run deterministic equation-consistency checks for Clause 11."""

    g_non_scattering = eq_47_total_solar_transmittance_non_scattering(0.90, 0.70)
    g_weighted = eq_48_total_solar_transmittance_weighted(0.75, 0.045, 0.196)
    f_movable = eq_49_movable_shading_reduction_factor(0.40, 0.60, 0.15)
    f_external = eq_50_external_shading_reduction_factor(120.0, 200.0)
    h_r = eq_51_external_radiative_heat_transfer_coefficient_w_m2k(0.90, 10.0)
    h_r_approx = approximate_external_radiative_heat_transfer_coefficient_w_m2k(0.90)

    a_glazed = eq_44_effective_collecting_area_glazed_m2(
        shading_reduction_movable=f_movable,
        total_solar_energy_transmittance=g_non_scattering,
        frame_area_fraction=0.25,
        projected_window_area_m2=12.0,
    )
    a_opaque = eq_45_effective_collecting_area_opaque_m2(
        solar_absorption_coefficient=0.60,
        external_surface_resistance_m2k_w=0.04,
        thermal_transmittance_w_m2k=0.30,
        projected_area_m2=100.0,
    )
    phi_r = eq_46_thermal_radiation_to_sky_w(0.04, 0.30, 100.0, h_r, 11.0)
    phi_element = eq_43_solar_heat_flow_element_w(f_external, a_glazed, 500.0, 0.5, phi_r)
    element = SolarBuildingElement(a_opaque, 400.0, shading_reduction_external=0.8, sky_form_factor=0.5, sky_radiation_heat_flow_w=20.0, element_type="opaque")
    sources = (SolarHeatSource(phi_element, "glazed", "window_1"), element)
    adjacent = (
        AdjacentUnconditionedSolarHeatSource(heat_flow_rate_w=100.0, b_tr=0.25, distribution_factor=0.4, element_type="sunspace"),
        AdjacentUnconditionedSolarHeatSource(heat_flow_rate_w=-20.0, b_tr=0.60, distribution_factor=1.0, element_type="special"),
    )
    phi_direct = _sum_solar_sources_w(sources)
    phi_adjacent = _sum_adjacent_sources_w(adjacent)
    phi_total = phi_direct + phi_adjacent
    q_sol_mj = eq_40_solar_heat_gains_monthly_or_seasonal_mj(sources, adjacent, 2.592)
    q_sol_kwh = eq_40_solar_heat_gains_monthly_or_seasonal_kwh_from_hours(sources, adjacent, 720.0)
    phi_hourly = eq_41_solar_heat_flow_simple_hourly_w(sources, adjacent)
    phi_average = eq_42_solar_heat_flow_simple_hourly_from_average_w(sources, adjacent)
    split = distribute_unconditioned_solar_source_by_floor_area(90.0, [30.0, 60.0])
    bundle = calculate_monthly_or_seasonal_solar_gains_bundle(sources, adjacent, 2.592)
    element_bundle = calculate_solar_gain_element_bundle(
        element_type="glazed",
        effective_collecting_area_m2=a_glazed,
        solar_irradiance_w_m2=500.0,
        shading_reduction_external=f_external,
        sky_form_factor=0.5,
        sky_radiation_heat_flow_w=phi_r,
    )

    checks = [
        {"check": "table_7_monthly_route", "pass": TABLE_7_SOLAR_HEAT_GAINS_PROCEDURE["seasonal_or_monthly"]["overall_solar_heat_gains"] == "11.2"},
        {"check": "table_7_simple_hourly_route", "pass": TABLE_7_SOLAR_HEAT_GAINS_PROCEDURE["simple_hourly"]["solar_heat_gain_elements"] == "11.3"},
        {"check": "table_7_detailed_no_overall", "pass": TABLE_7_SOLAR_HEAT_GAINS_PROCEDURE["detailed_simulation"]["overall_solar_heat_gains"] == "not_applicable"},
        {"check": "eq_40_monthly_mj", "pass": abs(q_sol_mj - phi_total * 2.592) < 1e-9},
        {"check": "eq_40_kwh_wrapper", "pass": abs(q_sol_kwh - phi_total * 720.0 / 1000.0) < 1e-9},
        {"check": "eq_41_hourly_phi", "pass": abs(phi_hourly - phi_total) < 1e-12},
        {"check": "eq_42_average_phi", "pass": abs(phi_average - phi_total) < 1e-12},
        {"check": "eq_43_element_phi", "pass": abs(phi_element - (f_external * a_glazed * 500.0 - 0.5 * phi_r)) < 1e-9},
        {"check": "eq_44_glazed_area", "pass": abs(a_glazed - f_movable * g_non_scattering * 0.75 * 12.0) < 1e-12},
        {"check": "eq_45_opaque_area", "pass": abs(a_opaque - 0.60 * 0.04 * 0.30 * 100.0) < 1e-12},
        {"check": "eq_46_sky_radiation", "pass": abs(phi_r - 0.04 * 0.30 * 100.0 * h_r * 11.0) < 1e-9},
        {"check": "eq_47_non_scattering_g", "pass": abs(g_non_scattering - 0.63) < 1e-12},
        {"check": "eq_48_weighted_g", "pass": abs(g_weighted - (0.75 * 0.045 + 0.25 * 0.196)) < 1e-12},
        {"check": "eq_49_movable_shading_factor", "pass": abs(f_movable - (((1 - 0.40) * 0.60 + 0.40 * 0.15) / 0.60)) < 1e-12},
        {"check": "eq_50_external_shading_factor", "pass": abs(f_external - 0.60) < 1e-12},
        {"check": "eq_51_radiative_coefficient", "pass": h_r > 0.0 and abs(h_r - 4 * 0.90 * STEFAN_BOLTZMANN_W_M2K4 * (10.0 + 273.0) ** 3) < 1e-12},
        {"check": "clause_11_4_6_approx_hr", "pass": abs(h_r_approx - 4.5) < 1e-12},
        {"check": "unconditioned_solar_source_floor_area_split", "pass": split == (30.0, 60.0)},
        {"check": "bundle_q_sol", "pass": abs(bundle["Phi_sol_total_W"] - phi_total) < 1e-12 and abs(bundle["Q_sol_MJ"] - q_sol_mj) < 1e-9},
        {"check": "element_bundle_phi", "pass": abs(float(element_bundle["Phi_sol_W"]) - phi_element) < 1e-9},
        {"check": "negative_solar_net_allowed", "pass": SolarHeatSource(-10.0, "other", "net_loss").value_w() == -10.0},
    ]

    return {
        "implemented_clause_11_equation_ids": sorted(IMPLEMENTED_CLAUSE_11_EQUATION_IDS),
        "implemented_clause_11_equation_count": len(IMPLEMENTED_CLAUSE_11_EQUATION_IDS),
        "implemented_clause_11_table_ids": sorted(IMPLEMENTED_CLAUSE_11_TABLE_IDS),
        "implemented_clause_11_table_count": len(IMPLEMENTED_CLAUSE_11_TABLE_IDS),
        "checks": checks,
        "all_checks_pass": all(c["pass"] for c in checks),
        "sample_values": {
            "g_non_scattering": g_non_scattering,
            "g_weighted": g_weighted,
            "f_movable": f_movable,
            "f_external": f_external,
            "h_r_w_m2k": h_r,
            "h_r_approx_w_m2k": h_r_approx,
            "a_glazed_m2": a_glazed,
            "a_opaque_m2": a_opaque,
            "phi_r_w": phi_r,
            "phi_element_w": phi_element,
            "phi_direct_w": phi_direct,
            "phi_adjacent_effective_w": phi_adjacent,
            "phi_total_w": phi_total,
            "eq_40_q_sol_mj": q_sol_mj,
            "eq_40_q_sol_kwh_wrapper": q_sol_kwh,
            "eq_41_phi_sol_w": phi_hourly,
            "eq_42_phi_sol_average_w": phi_average,
            "floor_area_split_w": split,
            "bundle": bundle,
            "element_bundle": element_bundle,
        },
    }
