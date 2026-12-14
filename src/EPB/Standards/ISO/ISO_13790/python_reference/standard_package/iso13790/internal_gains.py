"""ISO 13790:2008 Clause 10 internal heat gains.

This module implements the equation-level content of Clause 10 in an
explicit, audit-friendly form.

Implemented source references
-----------------------------
- Clause 10.1, Table 6: calculation procedure for internal heat gains by
  method type.
- Clause 10.2.1, Eq. (34): monthly/seasonal internal heat gains.
- Clause 10.2.2, Eq. (35): simple-hourly internal heat gains from hourly
  heat-flow rates.
- Clause 10.2.2, Eq. (36): simple-hourly internal heat gains from averaged
  heat-flow rates.
- Clause 10.3: internal heat-gain source categories and sign convention.
- Clause 10.4.4.1, Eq. (37)--(38): recoverable hot-water, mains-water and sewage losses.
- Clause 10.4.5.1, Eq. (39): recoverable heating, cooling and ventilation system losses.

Notes
-----
Clause 10 delegates most numerical input data to national values, Annex G, or
other system/use standards. The functions below implement the arithmetic
explicitly present in ISO 13790 Clause 10 and keep all source magnitudes and
reduction factors as explicit inputs.
"""
from __future__ import annotations

from dataclasses import dataclass
from math import isfinite
from typing import Iterable, Literal, Mapping, Sequence

CalculationMethod = Literal["seasonal_or_monthly", "simple_hourly", "detailed_simulation"]
InternalGainCategory = Literal[
    "occupants",
    "appliances",
    "lighting",
    "water_and_sewage",
    "hvac",
    "processes_and_goods",
    "other",
]


class ISO13790InternalGainsValueError(ValueError):
    """Raised when a Clause 10 internal-gains input is outside its valid domain."""


def _finite(name: str, value: float) -> float:
    value = float(value)
    if not isfinite(value):
        raise ISO13790InternalGainsValueError(f"{name} must be finite, got {value!r}")
    return value


def _non_negative(name: str, value: float) -> float:
    value = _finite(name, value)
    if value < 0.0:
        raise ISO13790InternalGainsValueError(f"{name} must be >= 0, got {value!r}")
    return value


def _reduction_factor(name: str, value: float) -> float:
    """Validate a temperature-reduction factor used in Eq. (34)--(36).

    The ISO 13790 Clause 10 relation uses (1 - b_tr,l) for an adjacent
    unconditioned space. b_tr,l is defined in ISO 13789. For the standard
    temperature-reduction-factor use case, values are expected in [0, 1].
    """

    value = _finite(name, value)
    if not 0.0 <= value <= 1.0:
        raise ISO13790InternalGainsValueError(f"{name} must be in [0, 1], got {value!r}")
    return value


@dataclass(frozen=True)
class InternalHeatSource:
    """Internal heat source within the considered building zone.

    Units:
    - heat_flow_rate_w: W

    A negative value is allowed, because Clause 10.3 treats a cold source
    removing heat from the zone as a source with a negative value.
    """

    heat_flow_rate_w: float
    category: InternalGainCategory = "other"
    name: str = "internal_source"

    def value_w(self) -> float:
        return _finite("heat_flow_rate_w", self.heat_flow_rate_w)


@dataclass(frozen=True)
class AdjacentUnconditionedInternalHeatSource:
    """Internal heat source located in an adjacent unconditioned space.

    Units:
    - heat_flow_rate_w: W
    - b_tr: dimensionless reduction factor from ISO 13789
    - distribution_factor: optional pre-split factor for sources adjacent to
      more than one conditioned zone. Clause 10.2 says such sources shall be
      divided between conditioned zones weighted by floor area; this class keeps
      that allocation explicit instead of hiding it.
    """

    heat_flow_rate_w: float
    b_tr: float
    distribution_factor: float = 1.0
    category: InternalGainCategory = "other"
    name: str = "adjacent_unconditioned_source"

    def effective_value_w(self) -> float:
        phi = _finite("heat_flow_rate_w", self.heat_flow_rate_w)
        b = _reduction_factor("b_tr", self.b_tr)
        f = _non_negative("distribution_factor", self.distribution_factor)
        return (1.0 - b) * f * phi


TABLE_6_INTERNAL_HEAT_GAINS_PROCEDURE: Mapping[CalculationMethod, Mapping[str, str]] = {
    "seasonal_or_monthly": {
        "overall_internal_heat_gains": "10.2",
        "internal_heat_gain_elements": "10.3",
        "input_data_and_boundary_conditions": "10.4",
    },
    "simple_hourly": {
        "overall_internal_heat_gains": "10.2",
        "internal_heat_gain_elements": "10.3",
        "input_data_and_boundary_conditions": "10.4",
    },
    "detailed_simulation": {
        "overall_internal_heat_gains": "not_applicable",
        "internal_heat_gain_elements": "10.3",
        "input_data_and_boundary_conditions": "10.4",
    },
}

INTERNAL_HEAT_GAIN_CATEGORIES: Mapping[InternalGainCategory, str] = {
    "occupants": "metabolic heat from occupants",
    "appliances": "dissipated heat from appliances",
    "lighting": "heat dissipated from lighting devices",
    "water_and_sewage": "heat dissipated from or absorbed by hot and mains water and sewage systems",
    "hvac": "heat dissipated from or absorbed by heating, cooling and ventilation systems",
    "processes_and_goods": "heat from or to processes and goods",
    "other": "explicit user-defined internal heat source or sink",
}


def _sum_internal_sources_w(sources: Iterable[InternalHeatSource | float]) -> float:
    total = 0.0
    for i, source in enumerate(sources):
        if isinstance(source, InternalHeatSource):
            total += source.value_w()
        else:
            total += _finite(f"internal_sources[{i}]", source)
    return total


def _sum_adjacent_sources_w(sources: Iterable[AdjacentUnconditionedInternalHeatSource]) -> float:
    return sum(source.effective_value_w() for source in sources)


def eq_34_internal_heat_gains_monthly_or_seasonal_mj(
    internal_sources_w: Sequence[InternalHeatSource | float] = (),
    adjacent_unconditioned_sources: Sequence[AdjacentUnconditionedInternalHeatSource] = (),
    duration_megaseconds: float = 0.0,
) -> float:
    """ISO 13790:2008 Eq. (34), Clause 10.2.1.

    Monthly/seasonal heat gains from internal heat sources in the considered
    building zone.

    Units:
    - internal_sources_w: W, time-average values Phi_int,mn,k
    - adjacent_unconditioned_sources: W with b_tr,l factors
    - duration_megaseconds: Ms
    - return: MJ

    The numeric conversion is implicit: W * megasecond = MJ. Negative source
    values are allowed for heat sinks.
    """

    t_ms = _non_negative("duration_megaseconds", duration_megaseconds)
    phi_total_w = _sum_internal_sources_w(internal_sources_w) + _sum_adjacent_sources_w(adjacent_unconditioned_sources)
    return phi_total_w * t_ms


def eq_34_internal_heat_gains_monthly_or_seasonal_kwh_from_hours(
    internal_sources_w: Sequence[InternalHeatSource | float] = (),
    adjacent_unconditioned_sources: Sequence[AdjacentUnconditionedInternalHeatSource] = (),
    duration_hours: float = 0.0,
) -> float:
    """Convenience wrapper for Eq. (34) returning kWh from an hourly duration.

    This is not a separate ISO equation. It is useful where calculation periods
    are stored in hours instead of megaseconds.
    """

    hours = _non_negative("duration_hours", duration_hours)
    phi_total_w = _sum_internal_sources_w(internal_sources_w) + _sum_adjacent_sources_w(adjacent_unconditioned_sources)
    return phi_total_w * hours / 1000.0


def eq_35_internal_heat_gains_simple_hourly_w(
    internal_sources_w: Sequence[InternalHeatSource | float] = (),
    adjacent_unconditioned_sources: Sequence[AdjacentUnconditionedInternalHeatSource] = (),
) -> float:
    """ISO 13790:2008 Eq. (35), Clause 10.2.2.

    Sum of hourly heat-flow rates from internal heat sources in the considered
    building zone.

    Units:
    - internal_sources_w: W, hourly Phi_int,k values
    - adjacent_unconditioned_sources: W with b_tr,l factors
    - return: W
    """

    return _sum_internal_sources_w(internal_sources_w) + _sum_adjacent_sources_w(adjacent_unconditioned_sources)


def eq_36_internal_heat_gains_simple_hourly_from_average_w(
    internal_sources_w: Sequence[InternalHeatSource | float] = (),
    adjacent_unconditioned_sources: Sequence[AdjacentUnconditionedInternalHeatSource] = (),
) -> float:
    """ISO 13790:2008 Eq. (36), Clause 10.2.2.

    National-choice alternative for the simple hourly method using time-average
    heat-flow rates over a given period.

    Units are identical to Eq. (35). This separate function exists for audit
    traceability even though the arithmetic is the same with averaged inputs.
    """

    return _sum_internal_sources_w(internal_sources_w) + _sum_adjacent_sources_w(adjacent_unconditioned_sources)


def distribute_unconditioned_source_by_floor_area(
    source_heat_flow_rate_w: float,
    conditioned_zone_floor_areas_m2: Sequence[float],
) -> tuple[float, ...]:
    """Allocate an adjacent unconditioned-space source by conditioned floor area.

    Clause 10.2 states that, when an adjacent unconditioned space is adjacent to
    more than one conditioned zone, the source heat-flow rate shall be divided
    between conditioned zones weighted by their floor areas as determined in 6.4.
    This helper performs that pre-split before Eq. (34)--(36) are applied.
    """

    phi = _finite("source_heat_flow_rate_w", source_heat_flow_rate_w)
    if not conditioned_zone_floor_areas_m2:
        raise ISO13790InternalGainsValueError("conditioned_zone_floor_areas_m2 must not be empty")
    areas = [_non_negative(f"conditioned_zone_floor_areas_m2[{i}]", a) for i, a in enumerate(conditioned_zone_floor_areas_m2)]
    area_total = sum(areas)
    if area_total <= 0.0:
        raise ISO13790InternalGainsValueError("sum of conditioned_zone_floor_areas_m2 must be > 0")
    return tuple(phi * a / area_total for a in areas)


def internal_heat_sources_from_category_values_w(
    *,
    occupants_w: float = 0.0,
    appliances_w: float = 0.0,
    lighting_w: float = 0.0,
    water_and_sewage_w: float = 0.0,
    hvac_w: float = 0.0,
    processes_and_goods_w: float = 0.0,
) -> tuple[InternalHeatSource, ...]:
    """Create Clause 10.3 category sources from explicit heat-flow values."""

    return (
        InternalHeatSource(occupants_w, "occupants", "occupants"),
        InternalHeatSource(appliances_w, "appliances", "appliances"),
        InternalHeatSource(lighting_w, "lighting", "lighting"),
        InternalHeatSource(water_and_sewage_w, "water_and_sewage", "water_and_sewage"),
        InternalHeatSource(hvac_w, "hvac", "hvac"),
        InternalHeatSource(processes_and_goods_w, "processes_and_goods", "processes_and_goods"),
    )


def calculate_monthly_or_seasonal_internal_gains_bundle(
    internal_sources_w: Sequence[InternalHeatSource | float] = (),
    adjacent_unconditioned_sources: Sequence[AdjacentUnconditionedInternalHeatSource] = (),
    duration_megaseconds: float = 0.0,
) -> dict[str, float]:
    """Audit-friendly bundle for Clause 10 monthly/seasonal calculations."""

    phi_direct = _sum_internal_sources_w(internal_sources_w)
    phi_adjacent = _sum_adjacent_sources_w(adjacent_unconditioned_sources)
    return {
        "Phi_int_direct_W": phi_direct,
        "Phi_int_adjacent_effective_W": phi_adjacent,
        "Phi_int_total_W": phi_direct + phi_adjacent,
        "Q_int_MJ": eq_34_internal_heat_gains_monthly_or_seasonal_mj(
            internal_sources_w=internal_sources_w,
            adjacent_unconditioned_sources=adjacent_unconditioned_sources,
            duration_megaseconds=duration_megaseconds,
        ),
    }


def eq_37_recoverable_water_and_sewage_heat_flow_w(
    phi_int_w_circ_w: float = 0.0,
    phi_int_w_other_w: float = 0.0,
    phi_int_msw_w: float = 0.0,
) -> float:
    """ISO 13790:2008 Eq. (37), Clause 10.4.4.1.

    Recoverable heat-flow rate from hot-water circulation, other hot-water
    losses, mains-water and sewage effects.

    Units:
    - all inputs: W
    - return: W

    Negative values are allowed where the source acts as a heat sink.
    """

    return (
        _finite("phi_int_w_circ_w", phi_int_w_circ_w)
        + _finite("phi_int_w_other_w", phi_int_w_other_w)
        + _finite("phi_int_msw_w", phi_int_msw_w)
    )


def eq_38_hot_water_circulation_heat_flow_w(
    q_int_w_circ_w_per_m: float,
    length_w_circ_m: float,
) -> float:
    """ISO 13790:2008 Eq. (38), Clause 10.4.4.1.

    Recoverable heat-flow rate from a permanent or time-controlled hot-water
    circulation system.

    Units:
    - q_int_w_circ_w_per_m: W/m
    - length_w_circ_m: m
    - return: W
    """

    q = _finite("q_int_w_circ_w_per_m", q_int_w_circ_w_per_m)
    length = _non_negative("length_w_circ_m", length_w_circ_m)
    return q * length


def eq_39_recoverable_hvac_heat_flow_w(
    phi_int_h_w: float = 0.0,
    phi_int_c_w: float = 0.0,
    phi_int_v_w: float = 0.0,
) -> float:
    """ISO 13790:2008 Eq. (39), Clause 10.4.5.1.

    Recoverable heat-flow rate from or to heating, cooling and ventilation
    systems.

    Units:
    - all inputs: W
    - return: W

    Sign convention: positive from the system to the indoor environment;
    negative from the indoor environment to the system, e.g. cold cooling pipes.
    """

    return (
        _finite("phi_int_h_w", phi_int_h_w)
        + _finite("phi_int_c_w", phi_int_c_w)
        + _finite("phi_int_v_w", phi_int_v_w)
    )


@dataclass(frozen=True)
class WaterAndSewageRecoverableLosses:
    """Clause 10.4.4 recoverable hot-water / mains-water / sewage source."""

    q_int_w_circ_w_per_m: float = 0.0
    length_w_circ_m: float = 0.0
    phi_int_w_other_w: float = 0.0
    phi_int_msw_w: float = 0.0

    def circulation_heat_flow_w(self) -> float:
        return eq_38_hot_water_circulation_heat_flow_w(self.q_int_w_circ_w_per_m, self.length_w_circ_m)

    def total_heat_flow_w(self) -> float:
        return eq_37_recoverable_water_and_sewage_heat_flow_w(
            self.circulation_heat_flow_w(),
            self.phi_int_w_other_w,
            self.phi_int_msw_w,
        )


@dataclass(frozen=True)
class HVACRecoverableLosses:
    """Clause 10.4.5 recoverable heating/cooling/ventilation system source."""

    phi_int_h_w: float = 0.0
    phi_int_c_w: float = 0.0
    phi_int_v_w: float = 0.0

    def total_heat_flow_w(self) -> float:
        return eq_39_recoverable_hvac_heat_flow_w(self.phi_int_h_w, self.phi_int_c_w, self.phi_int_v_w)


IMPLEMENTED_CLAUSE_10_EQUATION_IDS = {"EQ_34", "EQ_35", "EQ_36", "EQ_37", "EQ_38", "EQ_39"}
IMPLEMENTED_CLAUSE_10_TABLE_IDS = {"TBL_6"}


def run_clause_10_self_checks() -> dict[str, object]:
    """Run deterministic equation-consistency checks for Clause 10."""

    sources = internal_heat_sources_from_category_values_w(
        occupants_w=100.0,
        appliances_w=200.0,
        lighting_w=50.0,
        water_and_sewage_w=0.0,
        hvac_w=-20.0,
        processes_and_goods_w=10.0,
    )
    adjacent = (
        AdjacentUnconditionedInternalHeatSource(heat_flow_rate_w=100.0, b_tr=0.25, distribution_factor=0.4),
        AdjacentUnconditionedInternalHeatSource(heat_flow_rate_w=-50.0, b_tr=0.60, distribution_factor=1.0),
    )
    phi_direct = sum(s.value_w() for s in sources)
    phi_adjacent = sum(s.effective_value_w() for s in adjacent)
    phi_total = phi_direct + phi_adjacent
    q_int_mj = eq_34_internal_heat_gains_monthly_or_seasonal_mj(sources, adjacent, 2.592)
    q_int_kwh = eq_34_internal_heat_gains_monthly_or_seasonal_kwh_from_hours(sources, adjacent, 720.0)
    phi_hourly = eq_35_internal_heat_gains_simple_hourly_w(sources, adjacent)
    phi_average = eq_36_internal_heat_gains_simple_hourly_from_average_w(sources, adjacent)
    split = distribute_unconditioned_source_by_floor_area(90.0, [30.0, 60.0])
    bundle = calculate_monthly_or_seasonal_internal_gains_bundle(sources, adjacent, 2.592)
    phi_w_circ = eq_38_hot_water_circulation_heat_flow_w(4.0, 20.0)
    phi_wa = eq_37_recoverable_water_and_sewage_heat_flow_w(phi_w_circ, 30.0, -10.0)
    water_losses = WaterAndSewageRecoverableLosses(4.0, 20.0, 30.0, -10.0)
    phi_hvac = eq_39_recoverable_hvac_heat_flow_w(100.0, -25.0, 15.0)
    hvac_losses = HVACRecoverableLosses(100.0, -25.0, 15.0)
    checks = [
        {"check": "table_6_monthly_route", "pass": TABLE_6_INTERNAL_HEAT_GAINS_PROCEDURE["seasonal_or_monthly"]["overall_internal_heat_gains"] == "10.2"},
        {"check": "table_6_simple_hourly_route", "pass": TABLE_6_INTERNAL_HEAT_GAINS_PROCEDURE["simple_hourly"]["internal_heat_gain_elements"] == "10.3"},
        {"check": "table_6_detailed_no_overall", "pass": TABLE_6_INTERNAL_HEAT_GAINS_PROCEDURE["detailed_simulation"]["overall_internal_heat_gains"] == "not_applicable"},
        {"check": "clause_10_3_categories", "pass": set(INTERNAL_HEAT_GAIN_CATEGORIES) >= {"occupants", "appliances", "lighting", "water_and_sewage", "hvac", "processes_and_goods"}},
        {"check": "eq_34_monthly_mj", "pass": abs(q_int_mj - phi_total * 2.592) < 1e-9},
        {"check": "eq_34_kwh_wrapper", "pass": abs(q_int_kwh - phi_total * 720.0 / 1000.0) < 1e-9},
        {"check": "eq_35_hourly_phi", "pass": abs(phi_hourly - phi_total) < 1e-12},
        {"check": "eq_36_average_phi", "pass": abs(phi_average - phi_total) < 1e-12},
        {"check": "unconditioned_source_floor_area_split", "pass": split == (30.0, 60.0)},
        {"check": "bundle_q_int", "pass": abs(bundle["Phi_int_total_W"] - phi_total) < 1e-12 and abs(bundle["Q_int_MJ"] - q_int_mj) < 1e-9},
        {"check": "negative_heat_sink_allowed", "pass": InternalHeatSource(-10.0, "other", "sink").value_w() == -10.0},
        {"check": "eq_38_hot_water_circulation", "pass": abs(phi_w_circ - 80.0) < 1e-12},
        {"check": "eq_37_water_and_sewage_losses", "pass": abs(phi_wa - 100.0) < 1e-12 and abs(water_losses.total_heat_flow_w() - 100.0) < 1e-12},
        {"check": "eq_39_hvac_recoverable_losses", "pass": abs(phi_hvac - 90.0) < 1e-12 and abs(hvac_losses.total_heat_flow_w() - 90.0) < 1e-12},
    ]
    return {
        "implemented_clause_10_equation_ids": sorted(IMPLEMENTED_CLAUSE_10_EQUATION_IDS),
        "implemented_clause_10_equation_count": len(IMPLEMENTED_CLAUSE_10_EQUATION_IDS),
        "implemented_clause_10_table_ids": sorted(IMPLEMENTED_CLAUSE_10_TABLE_IDS),
        "implemented_clause_10_table_count": len(IMPLEMENTED_CLAUSE_10_TABLE_IDS),
        "checks": checks,
        "all_checks_pass": all(c["pass"] for c in checks),
        "sample_values": {
            "phi_direct_w": phi_direct,
            "phi_adjacent_effective_w": phi_adjacent,
            "phi_total_w": phi_total,
            "eq_34_q_int_mj": q_int_mj,
            "eq_34_q_int_kwh_wrapper": q_int_kwh,
            "eq_35_phi_int_w": phi_hourly,
            "eq_36_phi_int_average_w": phi_average,
            "floor_area_split_w": split,
            "bundle": bundle,
            "eq_38_phi_w_circ_w": phi_w_circ,
            "eq_37_phi_wa_w": phi_wa,
            "eq_39_phi_hvac_w": phi_hvac,
        },
    }
