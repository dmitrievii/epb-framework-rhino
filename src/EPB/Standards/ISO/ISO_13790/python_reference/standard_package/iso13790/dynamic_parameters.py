"""ISO 13790:2008 Clause 12 dynamic parameters.

This module implements Clause 12 equations and tables in an audit-friendly
form.  Each normative equation has a small named function where practical.

Implemented source references
-----------------------------
- Clause 12.2.1.1, Eq. (52)--(56): heating gain utilization factor
- Clause 12.2.1.2, Eq. (57)--(61): cooling loss utilization factor
- Clause 12.2.1.3, Eq. (62): building time constant
- Clause 12.2.2, Eq. (63)--(65): simple-hourly coupling to thermal mass
- Clause 12.3.1.1, Eq. (66): internal heat capacity
- Table 8: dynamic-parameter procedure by method type
- Table 9: heating utilization-factor reference parameters
- Table 10: cooling utilization-factor reference parameters
- Table 11: maximum effective thickness for internal heat capacity
- Table 12: default dynamic parameters by construction class

Notes
-----
The standard allows national values for several empirical/default parameters.
This module exposes default values as explicit tables, not hidden constants.
"""
from __future__ import annotations

from dataclasses import dataclass, asdict
from enum import Enum
from math import isclose, isfinite
from typing import Literal, Mapping, Sequence

CalculationMethod = Literal["monthly", "seasonal", "simple_hourly", "detailed_simulation"]
ConstructionClass = Literal["very_light", "light", "medium", "heavy", "very_heavy"]


class ISO13790ValueError(ValueError):
    """Raised when a Clause 12 input violates the implemented input domain."""


def _finite(name: str, value: float) -> float:
    value = float(value)
    if not isfinite(value):
        raise ISO13790ValueError(f"{name} must be finite, got {value!r}")
    return value


def _positive(name: str, value: float) -> float:
    value = _finite(name, value)
    if value <= 0.0:
        raise ISO13790ValueError(f"{name} must be > 0, got {value!r}")
    return value


def _non_negative(name: str, value: float) -> float:
    value = _finite(name, value)
    if value < 0.0:
        raise ISO13790ValueError(f"{name} must be >= 0, got {value!r}")
    return value


@dataclass(frozen=True)
class UtilizationReferenceParameters:
    """Reference numerical parameter and reference time constant.

    Units:
    - a0: dimensionless
    - tau0_h: h
    """

    a0: float
    tau0_h: float

    def __post_init__(self) -> None:
        _positive("a0", self.a0)
        _positive("tau0_h", self.tau0_h)


@dataclass(frozen=True)
class DynamicDefaults:
    """Table 12 default dynamic parameters for one construction class.

    Values are stored as multipliers of the conditioned floor area A_f.
    Units after multiplying by A_f:
    - C_m: J/K
    - A_m: m2
    """

    construction_class: ConstructionClass
    cm_monthly_seasonal_j_k_per_m2: float
    am_simple_hourly_m2_per_m2: float
    cm_simple_hourly_j_k_per_m2: float

    def values_for_floor_area(self, area_f_m2: float) -> dict[str, float]:
        area = _positive("area_f_m2", area_f_m2)
        return {
            "construction_class": self.construction_class,
            "cm_monthly_seasonal_j_k": self.cm_monthly_seasonal_j_k_per_m2 * area,
            "am_simple_hourly_m2": self.am_simple_hourly_m2_per_m2 * area,
            "cm_simple_hourly_j_k": self.cm_simple_hourly_j_k_per_m2 * area,
        }


@dataclass(frozen=True)
class DynamicParameters5R1C:
    """Combined dynamic parameters needed by the simple hourly 5R1C model."""

    cm_j_k: float
    am_m2: float
    h_tr_ms_w_k: float
    h_tr_em_w_k: float
    h_tr_op_w_k: float

    def __post_init__(self) -> None:
        for name, value in asdict(self).items():
            _positive(name, value)


# ---------------------------------------------------------------------------
# Tables 8--12
# ---------------------------------------------------------------------------

# ISO 13790:2008 Table 8.
TABLE_8_DYNAMIC_PARAMETER_PROCEDURE: dict[str, dict[str, str]] = {
    "seasonal_or_monthly": {
        "type_of_method": "Seasonal or monthly method",
        "dynamic_parameters": "12.2",
        "input_data_and_boundary_conditions": "12.3",
    },
    "simple_hourly": {
        "type_of_method": "Simple hourly method",
        "dynamic_parameters": "12.2",
        "input_data_and_boundary_conditions": "12.3",
    },
    "detailed_simulation": {
        "type_of_method": "Detailed simulation method",
        "dynamic_parameters": "Not applicable",
        "input_data_and_boundary_conditions": "12.3",
    },
}

# ISO 13790:2008 Table 9.
TABLE_9_HEATING_REFERENCE_PARAMETERS: dict[str, UtilizationReferenceParameters] = {
    "monthly": UtilizationReferenceParameters(a0=1.0, tau0_h=15.0),
    "seasonal": UtilizationReferenceParameters(a0=0.8, tau0_h=30.0),
}

# ISO 13790:2008 Table 10.
TABLE_10_COOLING_REFERENCE_PARAMETERS: dict[str, UtilizationReferenceParameters] = {
    "monthly": UtilizationReferenceParameters(a0=1.0, tau0_h=15.0),
    "seasonal": UtilizationReferenceParameters(a0=0.8, tau0_h=30.0),
}

# ISO 13790:2008 Table 11.
TABLE_11_MAX_THICKNESS_M: dict[str, float] = {
    "gain_or_loss_utilization_factor_period_of_variations_1_day": 0.10,
}

# ISO 13790:2008 Table 12.
TABLE_12_DEFAULT_DYNAMIC_PARAMETERS: dict[ConstructionClass, DynamicDefaults] = {
    "very_light": DynamicDefaults("very_light", 80_000.0, 2.5, 80_000.0),
    "light": DynamicDefaults("light", 110_000.0, 2.5, 110_000.0),
    "medium": DynamicDefaults("medium", 165_000.0, 2.5, 165_000.0),
    "heavy": DynamicDefaults("heavy", 260_000.0, 3.0, 260_000.0),
    "very_heavy": DynamicDefaults("very_heavy", 370_000.0, 3.5, 370_000.0),
}


# ---------------------------------------------------------------------------
# Clause 12.2.1.1 heating utilization factor
# ---------------------------------------------------------------------------


def eq_52_gain_utilization_factor_heating_positive_not_one(gamma_h: float, a_h: float) -> float:
    """ISO 13790:2008 Eq. (52), Clause 12.2.1.1.

    Valid for gamma_H > 0 and gamma_H != 1.
    """
    gamma = _positive("gamma_h", gamma_h)
    a = _positive("a_h", a_h)
    if isclose(gamma, 1.0, rel_tol=0.0, abs_tol=1e-12):
        raise ISO13790ValueError("Eq. (52) is not valid for gamma_h = 1; use Eq. (53)")
    return (1.0 - gamma**a) / (1.0 - gamma ** (a + 1.0))


def eq_53_gain_utilization_factor_heating_gamma_one(a_h: float) -> float:
    """ISO 13790:2008 Eq. (53), Clause 12.2.1.1."""
    a = _positive("a_h", a_h)
    return a / (a + 1.0)


def eq_54_gain_utilization_factor_heating_negative(gamma_h: float) -> float:
    """ISO 13790:2008 Eq. (54), Clause 12.2.1.1.

    Valid for gamma_H < 0.
    """
    gamma = _finite("gamma_h", gamma_h)
    if gamma >= 0.0:
        raise ISO13790ValueError("Eq. (54) is valid only for gamma_h < 0")
    return 1.0 / gamma


def eq_55_heat_balance_ratio_heating(q_h_gn: float, q_h_ht: float) -> float:
    """ISO 13790:2008 Eq. (55), Clause 12.2.1.1."""
    return _finite("q_h_gn", q_h_gn) / _finite("q_h_ht", q_h_ht)


def eq_56_numerical_parameter_heating(a_h_0: float, tau_h: float, tau_h_0: float) -> float:
    """ISO 13790:2008 Eq. (56), Clause 12.2.1.1."""
    return _positive("a_h_0", a_h_0) + _non_negative("tau_h", tau_h) / _positive("tau_h_0", tau_h_0)


def calc_gain_utilization_factor_heating(gamma_h: float, a_h: float) -> float:
    """Dispatch Eq. (52)--(54) for the heating gain utilization factor.

    ISO 13790 states Eq. (52) for gamma > 0, Eq. (53) for gamma = 1,
    and Eq. (54) for gamma < 0.  For gamma = 0, this implementation returns
    the mathematical limit of Eq. (52), equal to 1.0; if Q_H,gn is exactly zero,
    the factor has no influence on Q_H,nd in Eq. (3).
    """
    gamma = _finite("gamma_h", gamma_h)
    a = _positive("a_h", a_h)
    if isclose(gamma, 1.0, rel_tol=0.0, abs_tol=1e-12):
        return eq_53_gain_utilization_factor_heating_gamma_one(a)
    if gamma > 0.0:
        return eq_52_gain_utilization_factor_heating_positive_not_one(gamma, a)
    if gamma < 0.0:
        return eq_54_gain_utilization_factor_heating_negative(gamma)
    return 1.0


# ---------------------------------------------------------------------------
# Clause 12.2.1.2 cooling utilization factor
# ---------------------------------------------------------------------------


def eq_57_loss_utilization_factor_cooling_positive_not_one(gamma_c: float, a_c: float) -> float:
    """ISO 13790:2008 Eq. (57), Clause 12.2.1.2.

    Valid for gamma_C > 0 and gamma_C != 1.
    """
    gamma = _positive("gamma_c", gamma_c)
    a = _positive("a_c", a_c)
    if isclose(gamma, 1.0, rel_tol=0.0, abs_tol=1e-12):
        raise ISO13790ValueError("Eq. (57) is not valid for gamma_c = 1; use Eq. (58)")
    return (1.0 - gamma ** (-a)) / (1.0 - gamma ** (-(a + 1.0)))


def eq_58_loss_utilization_factor_cooling_gamma_one(a_c: float) -> float:
    """ISO 13790:2008 Eq. (58), Clause 12.2.1.2."""
    a = _positive("a_c", a_c)
    return a / (a + 1.0)


def eq_59_loss_utilization_factor_cooling_negative() -> float:
    """ISO 13790:2008 Eq. (59), Clause 12.2.1.2."""
    return 1.0


def eq_60_heat_balance_ratio_cooling(q_c_gn: float, q_c_ht: float) -> float:
    """ISO 13790:2008 Eq. (60), Clause 12.2.1.2."""
    return _finite("q_c_gn", q_c_gn) / _finite("q_c_ht", q_c_ht)


def eq_61_numerical_parameter_cooling(a_c_0: float, tau_c: float, tau_c_0: float) -> float:
    """ISO 13790:2008 Eq. (61), Clause 12.2.1.2."""
    return _positive("a_c_0", a_c_0) + _non_negative("tau_c", tau_c) / _positive("tau_c_0", tau_c_0)


def calc_loss_utilization_factor_cooling(gamma_c: float, a_c: float) -> float:
    """Dispatch Eq. (57)--(59) for the cooling loss utilization factor.

    ISO 13790 states Eq. (57) for gamma > 0, Eq. (58) for gamma = 1,
    and Eq. (59) for gamma < 0.  For gamma = 0, this implementation returns
    1.0, consistent with the non-positive limiting use in the monthly cooling
    balance where no positive gain/loss ratio is available.
    """
    gamma = _finite("gamma_c", gamma_c)
    a = _positive("a_c", a_c)
    if isclose(gamma, 1.0, rel_tol=0.0, abs_tol=1e-12):
        return eq_58_loss_utilization_factor_cooling_gamma_one(a)
    if gamma > 0.0:
        return eq_57_loss_utilization_factor_cooling_positive_not_one(gamma, a)
    return eq_59_loss_utilization_factor_cooling_negative()


# ---------------------------------------------------------------------------
# Clause 12.2.1.3 / 12.2.2 / 12.3.1.1
# ---------------------------------------------------------------------------


def eq_62_building_time_constant_h(cm_j_k: float, h_tr_adj_w_k: float, h_ve_adj_w_k: float) -> float:
    """ISO 13790:2008 Eq. (62), Clause 12.2.1.3."""
    cm = _positive("cm_j_k", cm_j_k)
    h_total = _non_negative("h_tr_adj_w_k", h_tr_adj_w_k) + _non_negative("h_ve_adj_w_k", h_ve_adj_w_k)
    if h_total <= 0.0:
        raise ISO13790ValueError("h_tr_adj_w_k + h_ve_adj_w_k must be > 0")
    return (cm / 3600.0) / h_total


def eq_63_h_tr_em(h_tr_op_w_k: float, h_tr_ms_w_k: float) -> float:
    """ISO 13790:2008 Eq. (63), Clause 12.2.2."""
    h_tr_op = _positive("h_tr_op_w_k", h_tr_op_w_k)
    h_tr_ms = _positive("h_tr_ms_w_k", h_tr_ms_w_k)
    denominator = 1.0 / h_tr_op - 1.0 / h_tr_ms
    if denominator <= 0.0:
        raise ISO13790ValueError(
            "Eq. (63) requires 1/H_tr,op - 1/H_tr,ms > 0; "
            f"got H_tr,op={h_tr_op}, H_tr,ms={h_tr_ms}"
        )
    return 1.0 / denominator


def eq_64_h_tr_ms(h_ms_w_m2k: float, area_mass_m2: float) -> float:
    """ISO 13790:2008 Eq. (64), Clause 12.2.2."""
    return _positive("h_ms_w_m2k", h_ms_w_m2k) * _positive("area_mass_m2", area_mass_m2)


def eq_65_effective_mass_area_m2(cm_j_k: float, kappa_j_j_m2k: Sequence[float], area_j_m2: Sequence[float]) -> float:
    """ISO 13790:2008 Eq. (65), Clause 12.2.2.

    A_m = C_m^2 / sum(A_j * kappa_j^2)
    """
    cm = _positive("cm_j_k", cm_j_k)
    if len(kappa_j_j_m2k) != len(area_j_m2) or not kappa_j_j_m2k:
        raise ISO13790ValueError("kappa_j_j_m2k and area_j_m2 must have equal non-zero length")
    denominator = 0.0
    for i, (kappa, area) in enumerate(zip(kappa_j_j_m2k, area_j_m2)):
        denominator += _positive(f"area_j_m2[{i}]", area) * _positive(f"kappa_j_j_m2k[{i}]", kappa) ** 2
    return cm**2 / denominator


def eq_66_internal_heat_capacity_j_k(kappa_j_j_m2k: Sequence[float], area_j_m2: Sequence[float]) -> float:
    """ISO 13790:2008 Eq. (66), Clause 12.3.1.1."""
    if len(kappa_j_j_m2k) != len(area_j_m2) or not kappa_j_j_m2k:
        raise ISO13790ValueError("kappa_j_j_m2k and area_j_m2 must have equal non-zero length")
    return sum(
        _positive(f"kappa_j_j_m2k[{i}]", kappa) * _positive(f"area_j_m2[{i}]", area)
        for i, (kappa, area) in enumerate(zip(kappa_j_j_m2k, area_j_m2))
    )


def table_9_heating_reference_parameters(method: Literal["monthly", "seasonal"]) -> UtilizationReferenceParameters:
    """Return ISO 13790 Table 9 default parameters for heating."""
    try:
        return TABLE_9_HEATING_REFERENCE_PARAMETERS[method]
    except KeyError as exc:
        raise ISO13790ValueError(f"method must be 'monthly' or 'seasonal', got {method!r}") from exc


def table_10_cooling_reference_parameters(method: Literal["monthly", "seasonal"]) -> UtilizationReferenceParameters:
    """Return ISO 13790 Table 10 default parameters for cooling."""
    try:
        return TABLE_10_COOLING_REFERENCE_PARAMETERS[method]
    except KeyError as exc:
        raise ISO13790ValueError(f"method must be 'monthly' or 'seasonal', got {method!r}") from exc


def table_12_default_dynamic_values(construction_class: ConstructionClass, area_f_m2: float) -> dict[str, float]:
    """Return ISO 13790 Table 12 default dynamic values for a floor area."""
    try:
        defaults = TABLE_12_DEFAULT_DYNAMIC_PARAMETERS[construction_class]
    except KeyError as exc:
        raise ISO13790ValueError(f"unknown construction class: {construction_class!r}") from exc
    return defaults.values_for_floor_area(area_f_m2)


def dynamic_parameters_5r1c_from_detailed_capacity(
    *,
    h_tr_op_w_k: float,
    kappa_j_j_m2k: Sequence[float],
    area_j_m2: Sequence[float],
    h_ms_w_m2k: float = 9.1,
) -> DynamicParameters5R1C:
    """Compute simple-hourly 5R1C dynamic parameters from element capacities.

    Uses Eq. (66), (65), (64), and (63), in that order.
    """
    cm = eq_66_internal_heat_capacity_j_k(kappa_j_j_m2k, area_j_m2)
    am = eq_65_effective_mass_area_m2(cm, kappa_j_j_m2k, area_j_m2)
    h_ms = eq_64_h_tr_ms(h_ms_w_m2k, am)
    h_em = eq_63_h_tr_em(h_tr_op_w_k, h_ms)
    return DynamicParameters5R1C(cm_j_k=cm, am_m2=am, h_tr_ms_w_k=h_ms, h_tr_em_w_k=h_em, h_tr_op_w_k=h_tr_op_w_k)


def dynamic_parameters_5r1c_from_table12(
    *,
    construction_class: ConstructionClass,
    area_f_m2: float,
    h_tr_op_w_k: float,
    h_ms_w_m2k: float = 9.1,
) -> DynamicParameters5R1C:
    """Compute simple-hourly 5R1C dynamic parameters from Table 12 defaults."""
    vals = table_12_default_dynamic_values(construction_class, area_f_m2)
    am = vals["am_simple_hourly_m2"]
    cm = vals["cm_simple_hourly_j_k"]
    h_ms = eq_64_h_tr_ms(h_ms_w_m2k, am)
    h_em = eq_63_h_tr_em(h_tr_op_w_k, h_ms)
    return DynamicParameters5R1C(cm_j_k=cm, am_m2=am, h_tr_ms_w_k=h_ms, h_tr_em_w_k=h_em, h_tr_op_w_k=h_tr_op_w_k)


def monthly_heating_utilization_from_table9(
    *,
    q_h_gn: float,
    q_h_ht: float,
    cm_j_k: float,
    h_tr_adj_w_k: float,
    h_ve_adj_w_k: float,
    method: Literal["monthly", "seasonal"] = "monthly",
) -> dict[str, float]:
    """Convenience path through Eq. (55), (62), (56), and Eq. (52)--(54)."""
    gamma = eq_55_heat_balance_ratio_heating(q_h_gn, q_h_ht)
    tau = eq_62_building_time_constant_h(cm_j_k, h_tr_adj_w_k, h_ve_adj_w_k)
    ref = table_9_heating_reference_parameters(method)
    a_h = eq_56_numerical_parameter_heating(ref.a0, tau, ref.tau0_h)
    eta = calc_gain_utilization_factor_heating(gamma, a_h)
    return {"gamma_h": gamma, "tau_h": tau, "a_h": a_h, "eta_h_gn": eta}


def monthly_cooling_utilization_from_table10(
    *,
    q_c_gn: float,
    q_c_ht: float,
    cm_j_k: float,
    h_tr_adj_w_k: float,
    h_ve_adj_w_k: float,
    method: Literal["monthly", "seasonal"] = "monthly",
) -> dict[str, float]:
    """Convenience path through Eq. (60), (62), (61), and Eq. (57)--(59)."""
    gamma = eq_60_heat_balance_ratio_cooling(q_c_gn, q_c_ht)
    tau = eq_62_building_time_constant_h(cm_j_k, h_tr_adj_w_k, h_ve_adj_w_k)
    ref = table_10_cooling_reference_parameters(method)
    a_c = eq_61_numerical_parameter_cooling(ref.a0, tau, ref.tau0_h)
    eta = calc_loss_utilization_factor_cooling(gamma, a_c)
    return {"gamma_c": gamma, "tau_c": tau, "a_c": a_c, "eta_c_ls": eta}


IMPLEMENTED_CLAUSE_12_EQUATION_IDS = {
    "EQ_52", "EQ_53", "EQ_54", "EQ_55", "EQ_56",
    "EQ_57", "EQ_58", "EQ_59", "EQ_60", "EQ_61",
    "EQ_62", "EQ_63", "EQ_64", "EQ_65", "EQ_66",
}

IMPLEMENTED_CLAUSE_12_TABLE_IDS = {"TBL_8", "TBL_9", "TBL_10", "TBL_11", "TBL_12"}
