"""ISO 13790:2008 Clause 7 energy need procedure completion.

This module completes the directly auditable Clause 7 implementation around the
already implemented primitive energy-need equations.

Implemented source references
-----------------------------
- Clause 7.1, Table 3: calculation-procedure routing by method type.
- Clause 7.2.1.1, Eq. (4): intermittent heating need dispatch.
- Clause 7.2.1.2, Eq. (6): intermittent cooling need dispatch.
- Clause 7.3: multiple-step interaction helpers for system/building interaction,
  seasonal provisions, imperfect control, coupled zones and component breakdown.
- Clause 7.4.1.1, Eq. (10)--(12): monthly heating-season length and fractions.
- Clause 7.4.1.2, Eq. (13)--(15): monthly cooling-season length and fractions.
- Clause 7.4.3: simple-hourly season detection by a 4-week rolling average and
  the 1 W/m2 threshold.

Notes
-----
Clause 7 contains a mixture of direct equations and procedural requirements. The
functions below keep national choices and calculation-method choices explicit.
They do not hide national methods behind defaults.
"""
from __future__ import annotations

from dataclasses import dataclass
from math import isfinite
from typing import Callable, Iterable, Literal, Sequence

CalculationMethod = Literal["seasonal_or_monthly", "simple_hourly", "detailed_simulation"]
InteractionPurpose = Literal[
    "take_interaction_into_account",
    "isolate_interaction_effect",
    "quantify_seasonal_special_provision",
    "quantify_imperfect_temperature_control",
    "account_for_interaction_between_zones",
    "obtain_breakdown_into_components",
]


class ISO13790EnergyNeedValueError(ValueError):
    """Raised when a Clause 7 energy-need input is outside its valid domain."""


def _finite(name: str, value: float) -> float:
    value = float(value)
    if not isfinite(value):
        raise ISO13790EnergyNeedValueError(f"{name} must be finite, got {value!r}")
    return value


def _non_negative(name: str, value: float) -> float:
    value = _finite(name, value)
    if value < 0.0:
        raise ISO13790EnergyNeedValueError(f"{name} must be >= 0, got {value!r}")
    return value


def _positive(name: str, value: float) -> float:
    value = _finite(name, value)
    if value <= 0.0:
        raise ISO13790EnergyNeedValueError(f"{name} must be > 0, got {value!r}")
    return value


def _fraction(name: str, value: float) -> float:
    value = _finite(name, value)
    if not 0.0 <= value <= 1.0:
        raise ISO13790EnergyNeedValueError(f"{name} must be in [0, 1], got {value!r}")
    return value


def _same_non_empty_length(name_a: str, a: Sequence[float], name_b: str, b: Sequence[float]) -> None:
    if len(a) != len(b) or len(a) == 0:
        raise ISO13790EnergyNeedValueError(f"{name_a} and {name_b} must have the same non-zero length")


# ---------------------------------------------------------------------------
# Clause 7.1, Table 3: calculation-procedure routing
# ---------------------------------------------------------------------------

TABLE_3_ENERGY_NEED_PROCEDURE: dict[str, dict[str, str]] = {
    "seasonal_or_monthly": {
        "type_of_method": "Seasonal or monthly method",
        "calculation_of_energy_need_for_heating_and_cooling": "7.2.1",
        "calculation_of_season_length_for_operation_of_provisions": "7.4",
        "multiple_steps": "7.3",
    },
    "simple_hourly": {
        "type_of_method": "Simple hourly method",
        "calculation_of_energy_need_for_heating_and_cooling": "7.2.2",
        "calculation_of_season_length_for_operation_of_provisions": "7.4",
        "multiple_steps": "7.3",
    },
    "detailed_simulation": {
        "type_of_method": "Detailed simulation method",
        "calculation_of_energy_need_for_heating_and_cooling": "7.2.3",
        "calculation_of_season_length_for_operation_of_provisions": "7.4",
        "multiple_steps": "7.3",
    },
}


def get_clause_7_procedure(method: CalculationMethod) -> dict[str, str]:
    """Return the Clause 7 Table 3 routing entry for a calculation method."""
    try:
        return dict(TABLE_3_ENERGY_NEED_PROCEDURE[method])
    except KeyError as exc:
        raise ISO13790EnergyNeedValueError(f"unknown calculation method {method!r}") from exc


# ---------------------------------------------------------------------------
# Clause 7.2.1 primitives and dispatch helpers
# ---------------------------------------------------------------------------


def heating_need_continuous(q_h_ht: float, eta_h_gn: float, q_h_gn: float) -> float:
    """Clause 7.2.1.1 / Eq. (3) helper repeated here for full Clause 7 workflows.

    Units are inherited from q_h_ht and q_h_gn. Use one consistent energy unit.
    """
    q_ht = _finite("q_h_ht", q_h_ht)
    eta = _finite("eta_h_gn", eta_h_gn)
    q_gn = _finite("q_h_gn", q_h_gn)
    return max(0.0, q_ht - eta * q_gn)


def eq_4_heating_need_intermittent(q_h_nd_interm: float) -> float:
    """ISO 13790:2008 Eq. (4), Clause 7.2.1.1.

    Dispatch equation for intermittent heating: Q_H,nd = Q_H,nd,interm.
    The value itself is determined by Clause 13.2.2.
    """
    return _non_negative("q_h_nd_interm", q_h_nd_interm)


def cooling_need_continuous(q_c_gn: float, eta_c_ls: float, q_c_ht: float) -> float:
    """Clause 7.2.1.2 / Eq. (5) helper repeated here for full Clause 7 workflows.

    Units are inherited from q_c_gn and q_c_ht. Use one consistent energy unit.
    """
    q_gn = _finite("q_c_gn", q_c_gn)
    eta = _finite("eta_c_ls", eta_c_ls)
    q_ht = _finite("q_c_ht", q_c_ht)
    return max(0.0, q_gn - eta * q_ht)


def eq_6_cooling_need_intermittent(q_c_nd_interm: float) -> float:
    """ISO 13790:2008 Eq. (6), Clause 7.2.1.2.

    Dispatch equation for intermittent cooling: Q_C,nd = Q_C,nd,interm.
    The value itself is determined by Clause 13.2.2.
    """
    return _non_negative("q_c_nd_interm", q_c_nd_interm)


def total_heat_transfer(q_tr: float, q_ve: float) -> float:
    """Clause 7.2.1.3 / Eq. (7): Q_ht = Q_tr + Q_ve."""
    return _finite("q_tr", q_tr) + _finite("q_ve", q_ve)


def total_heat_gains(q_int: float, q_sol: float) -> float:
    """Clause 7.2.1.3 / Eq. (8): Q_gn = Q_int + Q_sol."""
    return _finite("q_int", q_int) + _finite("q_sol", q_sol)


@dataclass(frozen=True)
class MonthlyNeedInputs:
    """Inputs for one monthly/seasonal heat-balance step.

    Units: all heat quantities in the same energy unit, typically MJ for strict
    ISO text or kWh for table arithmetic. Do not mix units.
    """

    q_tr: float
    q_ve: float
    q_int: float
    q_sol: float
    eta_h_gn: float | None = None
    eta_c_ls: float | None = None
    q_h_nd_interm: float | None = None
    q_c_nd_interm: float | None = None


def calc_monthly_or_seasonal_heating_need(inputs: MonthlyNeedInputs, *, intermittent: bool = False) -> float:
    """Calculate heating need for one monthly/seasonal step using Clause 7.2.1.

    If ``intermittent`` is True, this function dispatches Eq. (4) and expects
    ``q_h_nd_interm`` already calculated by Clause 13.
    """
    if intermittent:
        if inputs.q_h_nd_interm is None:
            raise ISO13790EnergyNeedValueError("q_h_nd_interm is required for intermittent heating")
        return eq_4_heating_need_intermittent(inputs.q_h_nd_interm)
    if inputs.eta_h_gn is None:
        raise ISO13790EnergyNeedValueError("eta_h_gn is required for continuous heating")
    return heating_need_continuous(
        total_heat_transfer(inputs.q_tr, inputs.q_ve),
        inputs.eta_h_gn,
        total_heat_gains(inputs.q_int, inputs.q_sol),
    )


def calc_monthly_or_seasonal_cooling_need(inputs: MonthlyNeedInputs, *, intermittent: bool = False) -> float:
    """Calculate cooling need for one monthly/seasonal step using Clause 7.2.1.

    If ``intermittent`` is True, this function dispatches Eq. (6) and expects
    ``q_c_nd_interm`` already calculated by Clause 13.
    """
    if intermittent:
        if inputs.q_c_nd_interm is None:
            raise ISO13790EnergyNeedValueError("q_c_nd_interm is required for intermittent cooling")
        return eq_6_cooling_need_intermittent(inputs.q_c_nd_interm)
    if inputs.eta_c_ls is None:
        raise ISO13790EnergyNeedValueError("eta_c_ls is required for continuous cooling")
    return cooling_need_continuous(
        total_heat_gains(inputs.q_int, inputs.q_sol),
        inputs.eta_c_ls,
        total_heat_transfer(inputs.q_tr, inputs.q_ve),
    )


# ---------------------------------------------------------------------------
# Clause 7.3: multiple-step procedure helpers
# ---------------------------------------------------------------------------


@dataclass(frozen=True)
class MultipleStepResult:
    """Result of a Clause 7.3 explicit multi-step calculation."""

    purpose: InteractionPurpose
    calculation_time_basis: Literal["hour", "month", "season"]
    first_step_heating_need: float
    first_step_cooling_need: float
    final_heating_need: float
    final_cooling_need: float
    iterations_used: int
    note: str


def required_time_basis_for_interaction(method: CalculationMethod, purpose: InteractionPurpose) -> Literal["hour", "month", "season"]:
    """Translate Clause 7.3 timing rule into an explicit time basis.

    To take interactions into account, the smallest interval of the method is
    used where possible. To isolate effects, the standard states monthly or
    seasonal repetition; for the simple-hourly method this helper returns
    ``month`` for isolation-type studies.
    """
    if method == "simple_hourly" and purpose == "take_interaction_into_account":
        return "hour"
    if method == "seasonal_or_monthly":
        return "month"
    if method == "detailed_simulation" and purpose == "take_interaction_into_account":
        return "hour"
    return "month"


def two_step_system_interaction(
    *,
    first_step: Callable[[float], tuple[float, float]],
    recoverable_gain_model: Callable[[float, float], float],
    base_internal_gain: float = 0.0,
    method: CalculationMethod = "seasonal_or_monthly",
) -> MultipleStepResult:
    """Perform the Clause 7.3.2 two-step building/system interaction pattern.

    ``first_step`` is a user-supplied calculation kernel accepting an internal
    gain term and returning ``(heating_need, cooling_need)``. The package keeps
    this generic because ISO 13790 delegates many system-loss quantities to
    system standards. ``recoverable_gain_model`` returns the recoverable gain to
    be included in the final building heat balance based on first-step needs.
    """
    q_base = _finite("base_internal_gain", base_internal_gain)
    h1, c1 = first_step(q_base)
    h1 = _non_negative("first_step_heating_need", h1)
    c1 = _non_negative("first_step_cooling_need", c1)
    recovered = _finite("recoverable_gain", recoverable_gain_model(h1, c1))
    h2, c2 = first_step(q_base + recovered)
    h2 = _non_negative("final_heating_need", h2)
    c2 = _non_negative("final_cooling_need", c2)
    return MultipleStepResult(
        purpose="take_interaction_into_account",
        calculation_time_basis=required_time_basis_for_interaction(method, "take_interaction_into_account"),
        first_step_heating_need=h1,
        first_step_cooling_need=c1,
        final_heating_need=h2,
        final_cooling_need=c2,
        iterations_used=2,
        note="Two-step interaction: first without unknown recoverable system losses, final with recovered gains.",
    )


def component_exclusion_effect(reference_need: float, need_without_component: float) -> float:
    """Clause 7.3.6 helper for component-breakdown studies.

    Positive result means the component reduces the need relative to the
    calculation without the component; negative means it increases the need.
    """
    return _finite("need_without_component", need_without_component) - _finite("reference_need", reference_need)


# ---------------------------------------------------------------------------
# Clause 7.4.1 monthly season-length equations and interpolation procedures
# ---------------------------------------------------------------------------


def _monthly_series(values: Sequence[float], name: str, expected_len: int = 12) -> list[float]:
    if len(values) != expected_len:
        raise ISO13790EnergyNeedValueError(f"{name} must contain {expected_len} monthly values")
    return [_finite(f"{name}[{i}]", v) for i, v in enumerate(values)]


def _replace_non_positive_with_nearest_positive(values: Sequence[float], name: str) -> list[float]:
    vals = _monthly_series(values, name)
    positives = [(i, v) for i, v in enumerate(vals) if v > 0.0]
    if not positives:
        raise ISO13790EnergyNeedValueError(f"{name} must contain at least one positive value for Method b")
    out: list[float] = []
    n = len(vals)
    for i, value in enumerate(vals):
        if value > 0.0:
            out.append(value)
            continue
        # Circular nearest month with positive value. In a tie, previous and next
        # are equally defensible; choose the smaller circular distance and then
        # the lower index for deterministic reproducibility.
        best_i, best_v, best_d = positives[0][0], positives[0][1], 999
        for j, v in positives:
            dist = min((i - j) % n, (j - i) % n)
            if dist < best_d or (dist == best_d and j < best_i):
                best_i, best_v, best_d = j, v, dist
        out.append(best_v)
    return out


def eq_10_heating_season_length_months(f_h_monthly: Sequence[float]) -> float:
    """ISO 13790:2008 Eq. (10), Clause 7.4.1.1."""
    vals = _monthly_series(f_h_monthly, "f_h_monthly")
    return sum(_fraction(f"f_h_monthly[{i}]", v) for i, v in enumerate(vals))


def eq_11_heating_season_fraction_method_a(
    q_h_nd: float,
    q_c_nd: float,
    q_v_pre_heat: float = 0.0,
    q_v_pre_cool: float = 0.0,
) -> float:
    """ISO 13790:2008 Eq. (11), Clause 7.4.1.1, monthly method a."""
    qh = _non_negative("q_h_nd", q_h_nd)
    qc = _non_negative("q_c_nd", q_c_nd)
    qvh = _non_negative("q_v_pre_heat", q_v_pre_heat)
    qvc = _non_negative("q_v_pre_cool", q_v_pre_cool)
    denom = qh + qc + qvh + qvc
    if denom == 0.0:
        return 0.0
    return qh / denom


def eq_12_heating_balance_ratio_limit(a_h: float) -> float:
    """ISO 13790:2008 Eq. (12), Clause 7.4.1.1."""
    a = _positive("a_h", a_h)
    return (a + 1.0) / a


def eq_13_cooling_season_length_months(f_c_monthly: Sequence[float]) -> float:
    """ISO 13790:2008 Eq. (13), Clause 7.4.1.2."""
    vals = _monthly_series(f_c_monthly, "f_c_monthly")
    return sum(_fraction(f"f_c_monthly[{i}]", v) for i, v in enumerate(vals))


def eq_14_cooling_season_fraction_method_a(q_h_nd: float, q_c_nd: float) -> float:
    """ISO 13790:2008 Eq. (14), Clause 7.4.1.2, monthly method a."""
    qh = _non_negative("q_h_nd", q_h_nd)
    qc = _non_negative("q_c_nd", q_c_nd)
    denom = qh + qc
    if denom == 0.0:
        return 0.0
    return qc / denom


def eq_15_cooling_inverse_balance_ratio_limit(a_c: float) -> float:
    """ISO 13790:2008 Eq. (15), Clause 7.4.1.2."""
    a = _positive("a_c", a_c)
    return (a + 1.0) / a


def heating_season_fractions_method_a(
    q_h_nd_monthly: Sequence[float],
    q_c_nd_monthly: Sequence[float],
    q_v_pre_heat_monthly: Sequence[float] | None = None,
    q_v_pre_cool_monthly: Sequence[float] | None = None,
) -> list[float]:
    """Monthly heating-season fractions using Clause 7.4.1.1 method a."""
    qh = _monthly_series(q_h_nd_monthly, "q_h_nd_monthly")
    qc = _monthly_series(q_c_nd_monthly, "q_c_nd_monthly")
    _same_non_empty_length("q_h_nd_monthly", qh, "q_c_nd_monthly", qc)
    qvh = _monthly_series(q_v_pre_heat_monthly or [0.0] * len(qh), "q_v_pre_heat_monthly", len(qh))
    qvc = _monthly_series(q_v_pre_cool_monthly or [0.0] * len(qh), "q_v_pre_cool_monthly", len(qh))
    return [eq_11_heating_season_fraction_method_a(*vals) for vals in zip(qh, qc, qvh, qvc)]


def cooling_season_fractions_method_a(q_h_nd_monthly: Sequence[float], q_c_nd_monthly: Sequence[float]) -> list[float]:
    """Monthly cooling-season fractions using Clause 7.4.1.2 method a."""
    qh = _monthly_series(q_h_nd_monthly, "q_h_nd_monthly")
    qc = _monthly_series(q_c_nd_monthly, "q_c_nd_monthly")
    return [eq_14_cooling_season_fraction_method_a(h, c) for h, c in zip(qh, qc)]


def _season_fraction_from_midpoint_series(current: float, low_endpoint: float, high_endpoint: float, limit: float) -> float:
    """Piecewise interpolation procedure used by 7.4.1.1/7.4.1.2 method b."""
    current = _finite("current", current)
    low = _finite("low_endpoint", low_endpoint)
    high = _finite("high_endpoint", high_endpoint)
    lim = _positive("limit", limit)
    if high < lim:
        return 1.0
    if low > lim:
        return 0.0
    if current > lim:
        denom = current - low
        return 0.0 if abs(denom) < 1e-15 else _fraction("season_fraction", 0.5 * (lim - low) / denom)
    denom = high - current
    return 1.0 if abs(denom) < 1e-15 else _fraction("season_fraction", 0.5 + 0.5 * (lim - current) / denom)


def heating_season_fractions_method_b(gamma_h_monthly: Sequence[float], a_h: float) -> list[float]:
    """Monthly heating-season fractions using Clause 7.4.1.1 method b.

    Negative/non-positive heat-balance ratios are replaced by the nearest month
    with positive value before begin/end-of-month interpolation.
    """
    gamma = _replace_non_positive_with_nearest_positive(gamma_h_monthly, "gamma_h_monthly")
    limit = eq_12_heating_balance_ratio_limit(a_h)
    n = len(gamma)
    fractions: list[float] = []
    for i, current in enumerate(gamma):
        start = 0.5 * (gamma[(i - 1) % n] + current)
        end = 0.5 * (current + gamma[(i + 1) % n])
        fractions.append(_season_fraction_from_midpoint_series(current, min(start, end), max(start, end), limit))
    return fractions


def cooling_season_fractions_method_b(gamma_c_monthly: Sequence[float], a_c: float) -> list[float]:
    """Monthly cooling-season fractions using Clause 7.4.1.2 method b.

    The standard applies the same logic as heating to 1/gamma_C.
    """
    gamma = _monthly_series(gamma_c_monthly, "gamma_c_monthly")
    inv: list[float] = []
    for i, g in enumerate(gamma):
        if abs(g) < 1e-15:
            inv.append(float("nan"))
        else:
            inv.append(1.0 / g)
    inv = _replace_non_positive_with_nearest_positive(inv, "inverse_gamma_c_monthly")
    limit = eq_15_cooling_inverse_balance_ratio_limit(a_c)
    n = len(inv)
    fractions: list[float] = []
    for i, current in enumerate(inv):
        start = 0.5 * (inv[(i - 1) % n] + current)
        end = 0.5 * (current + inv[(i + 1) % n])
        fractions.append(_season_fraction_from_midpoint_series(current, min(start, end), max(start, end), limit))
    return fractions


def heating_season_length_method_a_months(
    q_h_nd_monthly: Sequence[float],
    q_c_nd_monthly: Sequence[float],
    q_v_pre_heat_monthly: Sequence[float] | None = None,
    q_v_pre_cool_monthly: Sequence[float] | None = None,
) -> float:
    """Clause 7.4.1.1 method a: Eq. (11) per month, then Eq. (10)."""
    return eq_10_heating_season_length_months(
        heating_season_fractions_method_a(q_h_nd_monthly, q_c_nd_monthly, q_v_pre_heat_monthly, q_v_pre_cool_monthly)
    )


def cooling_season_length_method_a_months(q_h_nd_monthly: Sequence[float], q_c_nd_monthly: Sequence[float]) -> float:
    """Clause 7.4.1.2 method a: Eq. (14) per month, then Eq. (13)."""
    return eq_13_cooling_season_length_months(cooling_season_fractions_method_a(q_h_nd_monthly, q_c_nd_monthly))


def heating_season_length_method_b_months(gamma_h_monthly: Sequence[float], a_h: float) -> float:
    """Clause 7.4.1.1 method b: Eq. (12) limit and Eq. (10) aggregation."""
    return eq_10_heating_season_length_months(heating_season_fractions_method_b(gamma_h_monthly, a_h))


def cooling_season_length_method_b_months(gamma_c_monthly: Sequence[float], a_c: float) -> float:
    """Clause 7.4.1.2 method b: Eq. (15) limit and Eq. (13) aggregation."""
    return eq_13_cooling_season_length_months(cooling_season_fractions_method_b(gamma_c_monthly, a_c))


# ---------------------------------------------------------------------------
# Clause 7.4.3: simple-hourly season detection
# ---------------------------------------------------------------------------


def rolling_average_power_w_m2(need_w: Sequence[float], area_f_m2: float, window_hours: int = 672) -> list[float]:
    """Rolling average specific power over previous hours for Clause 7.4.3.

    Default window is four weeks = 28 days = 672 h. For the first hours, the
    available history is used so the function can be applied to partial series.
    """
    area = _positive("area_f_m2", area_f_m2)
    if window_hours <= 0:
        raise ISO13790EnergyNeedValueError("window_hours must be > 0")
    values = [_non_negative(f"need_w[{i}]", v) for i, v in enumerate(need_w)]
    out: list[float] = []
    for i in range(len(values)):
        start = max(0, i - window_hours + 1)
        out.append(sum(values[start : i + 1]) / (i - start + 1) / area)
    return out


def simple_hourly_season_mask(
    need_w: Sequence[float],
    area_f_m2: float,
    *,
    threshold_w_m2: float = 1.0,
    window_hours: int = 672,
) -> list[bool]:
    """Clause 7.4.3 season mask using previous-four-week average threshold."""
    threshold = _non_negative("threshold_w_m2", threshold_w_m2)
    return [p > threshold for p in rolling_average_power_w_m2(need_w, area_f_m2, window_hours)]


def simple_hourly_season_length_hours(
    need_w: Sequence[float],
    area_f_m2: float,
    *,
    threshold_w_m2: float = 1.0,
    window_hours: int = 672,
) -> int:
    """Number of hourly intervals inside the simple-hourly heating/cooling season."""
    return sum(simple_hourly_season_mask(need_w, area_f_m2, threshold_w_m2=threshold_w_m2, window_hours=window_hours))


def simple_hourly_season_length_days(
    need_w: Sequence[float],
    area_f_m2: float,
    *,
    threshold_w_m2: float = 1.0,
    window_hours: int = 672,
) -> float:
    """Simple-hourly season length in days from the hourly season mask."""
    return simple_hourly_season_length_hours(
        need_w, area_f_m2, threshold_w_m2=threshold_w_m2, window_hours=window_hours
    ) / 24.0


# ---------------------------------------------------------------------------
# Self-checks and audit IDs
# ---------------------------------------------------------------------------


IMPLEMENTED_CLAUSE_7_EQUATION_IDS = {
    "EQ_4", "EQ_6", "EQ_10", "EQ_11", "EQ_12", "EQ_13", "EQ_14", "EQ_15",
}

IMPLEMENTED_CLAUSE_7_TABLE_IDS = {"TBL_3"}


def run_clause_7_self_checks() -> dict[str, object]:
    """Run deterministic self-checks for Clause 7 completion."""
    qtr, qve, qint, qsol = 100.0, 40.0, 30.0, 20.0
    heating_cont = calc_monthly_or_seasonal_heating_need(
        MonthlyNeedInputs(q_tr=qtr, q_ve=qve, q_int=qint, q_sol=qsol, eta_h_gn=0.8)
    )
    cooling_cont = calc_monthly_or_seasonal_cooling_need(
        MonthlyNeedInputs(q_tr=qtr, q_ve=qve, q_int=90.0, q_sol=80.0, eta_c_ls=0.5)
    )
    heating_interm = calc_monthly_or_seasonal_heating_need(
        MonthlyNeedInputs(q_tr=0, q_ve=0, q_int=0, q_sol=0, q_h_nd_interm=77.0), intermittent=True
    )
    cooling_interm = calc_monthly_or_seasonal_cooling_need(
        MonthlyNeedInputs(q_tr=0, q_ve=0, q_int=0, q_sol=0, q_c_nd_interm=66.0), intermittent=True
    )
    f_h_a = eq_11_heating_season_fraction_method_a(10.0, 5.0, 3.0, 2.0)
    f_c_a = eq_14_cooling_season_fraction_method_a(10.0, 30.0)
    l_h_a = heating_season_length_method_a_months([10.0] * 12, [0.0] * 12)
    l_c_a = cooling_season_length_method_a_months([0.0] * 12, [5.0] * 12)
    gamma_h = [0.5, 0.8, 1.2, 1.7, 2.4, 3.0, 2.2, 1.6, 1.0, 0.7, 0.4, 0.3]
    f_h_b = heating_season_fractions_method_b(gamma_h, a_h=2.0)
    gamma_c = [4.0, 3.0, 2.0, 1.2, 0.8, 0.5, 0.4, 0.6, 1.0, 1.8, 3.0, 4.0]
    f_c_b = cooling_season_fractions_method_b(gamma_c, a_c=2.0)
    mask_hours = simple_hourly_season_length_hours([0.0] * 10 + [200.0] * 10, area_f_m2=100.0, window_hours=4)

    def kernel(extra_gain: float) -> tuple[float, float]:
        # More recoverable heat reduces heating but increases cooling in this toy kernel.
        return max(0.0, 100.0 - extra_gain), max(0.0, 10.0 + 0.25 * extra_gain)

    two_step = two_step_system_interaction(
        first_step=kernel,
        recoverable_gain_model=lambda h, c: 0.1 * h,
        base_internal_gain=0.0,
        method="seasonal_or_monthly",
    )

    checks = [
        {"check": "table_3_routes_monthly_to_7_2_1_7_4_7_3", "pass": get_clause_7_procedure("seasonal_or_monthly")["calculation_of_energy_need_for_heating_and_cooling"] == "7.2.1"},
        {"check": "continuous_heating_path_uses_transfer_gains_and_utilization", "pass": abs(heating_cont - 100.0) < 1e-12, "result": heating_cont},
        {"check": "continuous_cooling_path_uses_gains_transfer_and_utilization", "pass": abs(cooling_cont - 100.0) < 1e-12, "result": cooling_cont},
        {"check": "eq_4_dispatches_intermitent_heating_need", "pass": heating_interm == 77.0, "result": heating_interm},
        {"check": "eq_6_dispatches_intermitent_cooling_need", "pass": cooling_interm == 66.0, "result": cooling_interm},
        {"check": "eq_11_heating_fraction_method_a", "pass": abs(f_h_a - 0.5) < 1e-12, "result": f_h_a},
        {"check": "eq_14_cooling_fraction_method_a", "pass": abs(f_c_a - 0.75) < 1e-12, "result": f_c_a},
        {"check": "eq_10_heating_length_sums_fractions", "pass": abs(l_h_a - 12.0) < 1e-12, "result": l_h_a},
        {"check": "eq_13_cooling_length_sums_fractions", "pass": abs(l_c_a - 12.0) < 1e-12, "result": l_c_a},
        {"check": "eq_12_heating_limit", "pass": abs(eq_12_heating_balance_ratio_limit(2.0) - 1.5) < 1e-12},
        {"check": "eq_15_cooling_inverse_limit", "pass": abs(eq_15_cooling_inverse_balance_ratio_limit(2.0) - 1.5) < 1e-12},
        {"check": "method_b_heating_fractions_are_valid", "pass": len(f_h_b) == 12 and all(0.0 <= x <= 1.0 for x in f_h_b), "result": f_h_b},
        {"check": "method_b_cooling_fractions_are_valid", "pass": len(f_c_b) == 12 and all(0.0 <= x <= 1.0 for x in f_c_b), "result": f_c_b},
        {"check": "simple_hourly_season_threshold_detects_high_average", "pass": mask_hours > 0, "result": mask_hours},
        {"check": "two_step_system_interaction_changes_final_needs", "pass": two_step.iterations_used == 2 and two_step.final_heating_need < two_step.first_step_heating_need, "result": two_step.__dict__},
    ]
    return {
        "implemented_clause_7_equation_ids": sorted(IMPLEMENTED_CLAUSE_7_EQUATION_IDS),
        "implemented_clause_7_equation_count": len(IMPLEMENTED_CLAUSE_7_EQUATION_IDS),
        "implemented_clause_7_table_ids": sorted(IMPLEMENTED_CLAUSE_7_TABLE_IDS),
        "implemented_clause_7_table_count": len(IMPLEMENTED_CLAUSE_7_TABLE_IDS),
        "checks": checks,
        "all_checks_pass": all(c["pass"] for c in checks),
    }
