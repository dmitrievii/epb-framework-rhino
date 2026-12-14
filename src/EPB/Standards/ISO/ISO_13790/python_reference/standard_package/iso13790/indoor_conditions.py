"""ISO 13790:2008 Clause 13 indoor conditions.

This module implements the equation-level content of Clause 13 in an
explicit, audit-friendly form.

Implemented source references
-----------------------------
- Clause 13.1, Table 13: calculation procedures for heating/cooling modes by
  method type.
- Clause 13.2.1: continuous and quasi-continuous heating/cooling mode helpers.
- Clause 13.2.2.1, Eq. (67)--(68): intermittent heating correction for monthly
  and seasonal methods.
- Clause 13.2.2.2, Eq. (69)--(70): intermittent cooling correction for monthly
  and seasonal methods.
- Clause 13.2.3: schedule-based set-points for simple-hourly and detailed
  simulation methods.
- Clause 13.2.4, Eq. (71)--(72): unoccupied-period correction.
- Clause 13.3: boundary conditions and national/default set-point data handling.

Notes
-----
Clause 13 contains several national-choice hooks. This module therefore keeps
thresholds, set-points and schedule decisions explicit and avoids hidden default
assumptions beyond the empirical b_red = 3 values stated in the clause.
"""
from __future__ import annotations

from dataclasses import dataclass
from math import isfinite
from typing import Iterable, Literal, Mapping, Sequence

CalculationMethod = Literal["seasonal", "monthly", "simple_hourly", "detailed_simulation"]
ModeType = Literal["continuous", "intermittent", "unoccupied", "complicated"]
ServiceMode = Literal["heating", "cooling"]


class ISO13790IndoorConditionsValueError(ValueError):
    """Raised when a Clause 13 indoor-condition input is outside its valid domain."""


def _finite(name: str, value: float) -> float:
    value = float(value)
    if not isfinite(value):
        raise ISO13790IndoorConditionsValueError(f"{name} must be finite, got {value!r}")
    return value


def _non_negative(name: str, value: float) -> float:
    value = _finite(name, value)
    if value < 0.0:
        raise ISO13790IndoorConditionsValueError(f"{name} must be >= 0, got {value!r}")
    return value


def _positive(name: str, value: float) -> float:
    value = _finite(name, value)
    if value <= 0.0:
        raise ISO13790IndoorConditionsValueError(f"{name} must be > 0, got {value!r}")
    return value


def _fraction(name: str, value: float) -> float:
    value = _finite(name, value)
    if not 0.0 <= value <= 1.0:
        raise ISO13790IndoorConditionsValueError(f"{name} must be in [0, 1], got {value!r}")
    return value


TABLE_13_INDOOR_CONDITION_PROCEDURES: Mapping[CalculationMethod, Mapping[ModeType, str]] = {
    "seasonal": {
        "continuous": "13.2.1",
        "intermittent": "13.2.2",
        "unoccupied": "method_less_applicable",
        "complicated": "method_less_applicable",
    },
    "monthly": {
        "continuous": "13.2.1",
        "intermittent": "13.2.2",
        "unoccupied": "13.2.4_in_addition",
        "complicated": "method_less_applicable",
    },
    "simple_hourly": {
        "continuous": "13.2.3",
        "intermittent": "13.2.3",
        "unoccupied": "13.2.4_in_addition_or_direct_schedule",
        "complicated": "13.2.3",
    },
    "detailed_simulation": {
        "continuous": "13.2.3",
        "intermittent": "13.2.3",
        "unoccupied": "13.2.4_in_addition_or_direct_schedule",
        "complicated": "13.2.3",
    },
}


@dataclass(frozen=True)
class IndoorSetpointChoice:
    """Explicit source for an indoor-temperature set-point choice.

    Clause 13.3 allows values to be determined at national level; in the absence
    of national values, default values from Annex G may be used. This dataclass
    makes the source auditable.
    """

    service_mode: ServiceMode
    setpoint_deg_c: float
    source: str = "user_or_national_choice"
    corrected_for_control_or_emission: bool = False

    def value_deg_c(self) -> float:
        return _finite("setpoint_deg_c", self.setpoint_deg_c)


@dataclass(frozen=True)
class HourlySetpointPeriod:
    """One period in an hourly/weekly set-point schedule for Clause 13.2.3."""

    duration_hours: float
    setpoint_deg_c: float
    max_heating_power_w: float | None = None
    max_cooling_power_w: float | None = None

    def weighted_temperature(self) -> float:
        return _non_negative("duration_hours", self.duration_hours) * _finite("setpoint_deg_c", self.setpoint_deg_c)


def time_average_setpoint_deg_c(periods: Sequence[HourlySetpointPeriod]) -> float:
    """Time-average set-point temperature for quasi-continuous Mode A.

    This helper implements the time-averaging instruction of Clause 13.2.1.2;
    it is not numbered as a separate ISO equation.
    """

    if not periods:
        raise ISO13790IndoorConditionsValueError("periods must not be empty")
    total_h = sum(_non_negative(f"periods[{i}].duration_hours", p.duration_hours) for i, p in enumerate(periods))
    if total_h <= 0.0:
        raise ISO13790IndoorConditionsValueError("sum of schedule durations must be > 0")
    return sum(p.weighted_temperature() for p in periods) / total_h


def quasi_continuous_mode_a_applies(
    *,
    setpoint_variation_k: float,
    time_constant_h: float,
    shortest_reduced_period_h: float,
) -> bool:
    """Clause 13.2.1.2 Mode A condition.

    Mode A is available if the set-point variation is less than 3 K and/or the
    building time constant is less than 0.2 times the shortest reduced period.
    """

    dtheta = abs(_finite("setpoint_variation_k", setpoint_variation_k))
    tau = _positive("time_constant_h", time_constant_h)
    shortest = _positive("shortest_reduced_period_h", shortest_reduced_period_h)
    return dtheta < 3.0 or tau < 0.2 * shortest


def quasi_continuous_mode_b_applies(
    *,
    time_constant_h: float,
    longest_reduced_period_h: float,
) -> bool:
    """Clause 13.2.1.2 Mode B condition.

    Mode B is available if the building time constant is greater than three
    times the duration of the longest reduced period.
    """

    tau = _positive("time_constant_h", time_constant_h)
    longest = _positive("longest_reduced_period_h", longest_reduced_period_h)
    return tau > 3.0 * longest


def clamp_reduction_factor(value: float, minimum: float, maximum: float = 1.0) -> float:
    """Apply Clause 13 lower/upper bounds to an intermittency reduction factor."""

    raw = _finite("value", value)
    lo = _fraction("minimum", minimum)
    hi = _fraction("maximum", maximum)
    if lo > hi:
        raise ISO13790IndoorConditionsValueError("minimum must be <= maximum")
    return min(max(raw, lo), hi)


def eq_67_heating_need_intermittent_mj(q_h_nd_cont_mj: float, a_h_red: float) -> float:
    """ISO 13790:2008 Eq. (67), Clause 13.2.2.1.

    Intermittent-heating energy need from continuous-heating energy need.

    Units:
    - q_h_nd_cont_mj: MJ
    - a_h_red: dimensionless
    - return: MJ
    """

    q = _non_negative("q_h_nd_cont_mj", q_h_nd_cont_mj)
    a = _fraction("a_h_red", a_h_red)
    return a * q


def eq_68_reduction_factor_intermittent_heating(
    tau_h_0_h: float,
    tau_h: float,
    gamma_h: float,
    f_h_hr: float,
    b_h_red: float = 3.0,
) -> float:
    """ISO 13790:2008 Eq. (68), Clause 13.2.2.1.

    Dimensionless reduction factor for intermittent heating.

    Bounds applied: minimum f_h_hr, maximum 1.
    """

    tau0 = _positive("tau_h_0_h", tau_h_0_h)
    tau = _positive("tau_h", tau_h)
    gamma = _finite("gamma_h", gamma_h)
    f = _fraction("f_h_hr", f_h_hr)
    b = _non_negative("b_h_red", b_h_red)
    raw = 1.0 - b * (tau0 / tau) * gamma * (1.0 - f)
    return clamp_reduction_factor(raw, minimum=f, maximum=1.0)


def eq_69_cooling_need_intermittent_mj(q_c_nd_cont_mj: float, a_c_red: float) -> float:
    """ISO 13790:2008 Eq. (69), Clause 13.2.2.2.

    Intermittent-cooling energy need from continuous-cooling energy need.
    """

    q = _non_negative("q_c_nd_cont_mj", q_c_nd_cont_mj)
    a = _fraction("a_c_red", a_c_red)
    return a * q


def eq_70_reduction_factor_intermittent_cooling(
    tau_c_0_h: float,
    tau_h: float,
    gamma_c: float,
    f_c_day: float,
    b_c_red: float = 3.0,
) -> float:
    """ISO 13790:2008 Eq. (70), Clause 13.2.2.2.

    Dimensionless reduction factor for intermittent cooling.

    Bounds applied: minimum f_c_day, maximum 1.
    """

    tau0 = _positive("tau_c_0_h", tau_c_0_h)
    tau = _positive("tau_h", tau_h)
    gamma = _finite("gamma_c", gamma_c)
    f = _fraction("f_c_day", f_c_day)
    b = _non_negative("b_c_red", b_c_red)
    raw = 1.0 - b * (tau0 / tau) * gamma * (1.0 - f)
    return clamp_reduction_factor(raw, minimum=f, maximum=1.0)


def eq_71_heating_need_with_unoccupied_period_mj(
    q_h_nd_occ_mj: float,
    q_h_nd_nocc_mj: float,
    f_h_nocc: float,
) -> float:
    """ISO 13790:2008 Eq. (71), Clause 13.2.4.

    Linear interpolation between occupied and unoccupied monthly heating needs.
    """

    occ = _non_negative("q_h_nd_occ_mj", q_h_nd_occ_mj)
    nocc = _non_negative("q_h_nd_nocc_mj", q_h_nd_nocc_mj)
    f = _fraction("f_h_nocc", f_h_nocc)
    return (1.0 - f) * occ + f * nocc


def eq_72_cooling_need_with_unoccupied_period_mj(
    q_c_nd_occ_mj: float,
    q_c_nd_nocc_mj: float,
    f_c_nocc: float,
) -> float:
    """ISO 13790:2008 Eq. (72), Clause 13.2.4.

    Linear interpolation between occupied and unoccupied monthly cooling needs.
    """

    occ = _non_negative("q_c_nd_occ_mj", q_c_nd_occ_mj)
    nocc = _non_negative("q_c_nd_nocc_mj", q_c_nd_nocc_mj)
    f = _fraction("f_c_nocc", f_c_nocc)
    return (1.0 - f) * occ + f * nocc


def setpoint_schedule_values_deg_c(periods: Iterable[HourlySetpointPeriod]) -> tuple[float, ...]:
    """Return the set-point values from a simple-hourly/detailed schedule."""

    return tuple(_finite("setpoint_deg_c", p.setpoint_deg_c) for p in periods)


IMPLEMENTED_CLAUSE_13_EQUATION_IDS = {"EQ_67", "EQ_68", "EQ_69", "EQ_70", "EQ_71", "EQ_72"}
IMPLEMENTED_CLAUSE_13_TABLE_IDS = {"TBL_13"}


def run_clause_13_self_checks() -> dict[str, object]:
    """Run deterministic equation-consistency checks for Clause 13."""

    avg_set = time_average_setpoint_deg_c((HourlySetpointPeriod(12.0, 20.0), HourlySetpointPeriod(12.0, 16.0)))
    mode_a_1 = quasi_continuous_mode_a_applies(setpoint_variation_k=2.5, time_constant_h=10.0, shortest_reduced_period_h=20.0)
    mode_a_2 = quasi_continuous_mode_a_applies(setpoint_variation_k=5.0, time_constant_h=3.0, shortest_reduced_period_h=20.0)
    mode_b = quasi_continuous_mode_b_applies(time_constant_h=100.0, longest_reduced_period_h=24.0)
    a_h = eq_68_reduction_factor_intermittent_heating(tau_h_0_h=15.0, tau_h=150.0, gamma_h=0.5, f_h_hr=0.42)
    q_h = eq_67_heating_need_intermittent_mj(1000.0, a_h)
    a_c = eq_70_reduction_factor_intermittent_cooling(tau_c_0_h=30.0, tau_h=300.0, gamma_c=0.5, f_c_day=5.0 / 7.0)
    q_c = eq_69_cooling_need_intermittent_mj(800.0, a_c)
    h_unocc = eq_71_heating_need_with_unoccupied_period_mj(900.0, 300.0, 10.0 / 30.0)
    c_unocc = eq_72_cooling_need_with_unoccupied_period_mj(600.0, 120.0, 0.25)
    h_min = eq_68_reduction_factor_intermittent_heating(tau_h_0_h=15.0, tau_h=10.0, gamma_h=2.0, f_h_hr=0.42)
    h_max = eq_68_reduction_factor_intermittent_heating(tau_h_0_h=15.0, tau_h=100.0, gamma_h=-1.0, f_h_hr=0.42)
    c_min = eq_70_reduction_factor_intermittent_cooling(tau_c_0_h=30.0, tau_h=10.0, gamma_c=2.0, f_c_day=5.0 / 7.0)
    setpoint = IndoorSetpointChoice("heating", 20.0, source="national_choice")

    checks = [
        {"check": "table_13_monthly_unoccupied_route", "pass": TABLE_13_INDOOR_CONDITION_PROCEDURES["monthly"]["unoccupied"] == "13.2.4_in_addition"},
        {"check": "table_13_simple_hourly_complicated_route", "pass": TABLE_13_INDOOR_CONDITION_PROCEDURES["simple_hourly"]["complicated"] == "13.2.3"},
        {"check": "time_average_setpoint_mode_a", "pass": abs(avg_set - 18.0) < 1e-12},
        {"check": "quasi_continuous_mode_a_by_temperature", "pass": mode_a_1 is True},
        {"check": "quasi_continuous_mode_a_by_time_constant", "pass": mode_a_2 is True},
        {"check": "quasi_continuous_mode_b_by_time_constant", "pass": mode_b is True},
        {"check": "eq_68_heating_reduction_factor", "pass": abs(a_h - (1.0 - 3.0 * (15.0 / 150.0) * 0.5 * (1.0 - 0.42))) < 1e-12},
        {"check": "eq_67_heating_need_intermittent", "pass": abs(q_h - a_h * 1000.0) < 1e-12},
        {"check": "eq_70_cooling_reduction_factor", "pass": abs(a_c - (1.0 - 3.0 * (30.0 / 300.0) * 0.5 * (1.0 - 5.0 / 7.0))) < 1e-12},
        {"check": "eq_69_cooling_need_intermittent", "pass": abs(q_c - a_c * 800.0) < 1e-12},
        {"check": "eq_71_unoccupied_heating_linear_interpolation", "pass": abs(h_unocc - 700.0) < 1e-12},
        {"check": "eq_72_unoccupied_cooling_linear_interpolation", "pass": abs(c_unocc - 480.0) < 1e-12},
        {"check": "intermittency_lower_bound_heating", "pass": abs(h_min - 0.42) < 1e-12},
        {"check": "intermittency_upper_bound_heating", "pass": abs(h_max - 1.0) < 1e-12},
        {"check": "intermittency_lower_bound_cooling", "pass": abs(c_min - 5.0 / 7.0) < 1e-12},
        {"check": "setpoint_choice_source", "pass": setpoint.value_deg_c() == 20.0 and setpoint.source == "national_choice"},
    ]
    return {
        "implemented_clause_13_equation_ids": sorted(IMPLEMENTED_CLAUSE_13_EQUATION_IDS),
        "implemented_clause_13_equation_count": len(IMPLEMENTED_CLAUSE_13_EQUATION_IDS),
        "implemented_clause_13_table_ids": sorted(IMPLEMENTED_CLAUSE_13_TABLE_IDS),
        "implemented_clause_13_table_count": len(IMPLEMENTED_CLAUSE_13_TABLE_IDS),
        "checks": checks,
        "all_checks_pass": all(c["pass"] for c in checks),
        "sample_values": {
            "time_average_setpoint_deg_c": avg_set,
            "a_h_red": a_h,
            "q_h_nd_interm_mj": q_h,
            "a_c_red": a_c,
            "q_c_nd_interm_mj": q_c,
            "q_h_nd_unoccupied_mj": h_unocc,
            "q_c_nd_unoccupied_mj": c_unocc,
        },
    }
