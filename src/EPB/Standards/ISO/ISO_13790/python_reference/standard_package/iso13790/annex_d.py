"""ISO 13790:2008 Annex D alternative monthly cooling formulation.

Implemented source references
-----------------------------
- Annex D.2, Eq. (D.1): alternative monthly cooling need based on the
  gain utilization factor.
- Annex D.4, Eq. (D.2): conversion between the loss-utilization and
  gain-utilization formulations for cooling.
- Annex D.4 text: cooling gain utilization factor is determined analogously
  to the heating gain utilization factor in Clause 12.2.1.1, using cooling
  reference parameters from Table 10.

Audit notes
-----------
Annex D is normative, but it is an alternative formulation.  The default
monthly cooling path in Clause 7.2.1.2 uses the loss utilization factor. Annex D
is useful for cross-checks because, with identical parameter values and identical
heat-gain / heat-transfer groupings, the alternative formulation must reproduce
Eq. (5).
"""
from __future__ import annotations

from math import isclose, isfinite
from typing import Literal

from .dynamic_parameters import (
    ISO13790ValueError,
    calc_gain_utilization_factor_heating,
    eq_60_heat_balance_ratio_cooling,
    eq_61_numerical_parameter_cooling,
    eq_62_building_time_constant_h,
    table_10_cooling_reference_parameters,
)


def _finite(name: str, value: float) -> float:
    value = float(value)
    if not isfinite(value):
        raise ISO13790ValueError(f"{name} must be finite, got {value!r}")
    return value


def _non_negative(name: str, value: float) -> float:
    value = _finite(name, value)
    if value < 0.0:
        raise ISO13790ValueError(f"{name} must be >= 0, got {value!r}")
    return value


def _positive(name: str, value: float) -> float:
    value = _finite(name, value)
    if value <= 0.0:
        raise ISO13790ValueError(f"{name} must be > 0, got {value!r}")
    return value


# Annex D contains no tables. This registry exists for consistency with the
# other annex modules.
IMPLEMENTED_ANNEX_D_TABLE_IDS: set[str] = set()


def eq_d1_cooling_need_alternative_mj(q_c_gn_mj: float, eta_c_gn: float) -> float:
    """ISO 13790:2008 Eq. (D.1), Annex D.2.

    Alternative monthly cooling need:

        Q_C,nd = (1 - eta_C,gn) * Q_C,gn

    The result is constrained to be >= 0 as stated in Annex D.2.
    Units are inherited from ``q_c_gn_mj``. Use MJ for strict standard use;
    kWh may be used for table arithmetic if all terms use kWh consistently.
    """
    q_gn = _non_negative("q_c_gn_mj", q_c_gn_mj)
    eta = _finite("eta_c_gn", eta_c_gn)
    return max(0.0, (1.0 - eta) * q_gn)


def eq_d2_gain_utilization_from_loss_utilization(eta_c_ls: float, gamma_c: float) -> float:
    """ISO 13790:2008 Eq. (D.2), Annex D.4.

    Convert the cooling loss utilization factor to the alternative cooling gain
    utilization factor, provided the same parameter values and same grouping of
    gains/losses are used.
    """
    gamma = _positive("gamma_c", gamma_c)
    eta_loss = _finite("eta_c_ls", eta_c_ls)
    return eta_loss / gamma


def loss_utilization_from_gain_utilization(eta_c_gn: float, gamma_c: float) -> float:
    """Inverse of Annex D Eq. (D.2), useful for audit cross-checks.

    ISO 13790 states that the conversion also works vice versa when the same
    parameter values are used.
    """
    return _finite("eta_c_gn", eta_c_gn) * _positive("gamma_c", gamma_c)


def calc_gain_utilization_factor_cooling_alternative(gamma_c: float, a_c: float) -> float:
    """Annex D.4 cooling gain utilization factor.

    Annex D.4 states that ``eta_C,gn`` is determined analogously to the heating
    gain-utilization factor in Clause 12.2.1.1, replacing heating by cooling.

    Domain note: Annex D warns that this formulation does not provide values
    for negative heat-balance ratios. Therefore this function rejects
    ``gamma_c < 0`` instead of silently applying the heating negative-gamma case.
    """
    gamma = _finite("gamma_c", gamma_c)
    if gamma < 0.0:
        raise ISO13790ValueError("Annex D cooling gain utilization is not defined for gamma_c < 0")
    return calc_gain_utilization_factor_heating(gamma, a_c)


def monthly_cooling_alternative_utilization_from_table10(
    *,
    q_c_gn: float,
    q_c_ht: float,
    cm_j_k: float,
    h_tr_adj_w_k: float,
    h_ve_adj_w_k: float,
    method: Literal["monthly", "seasonal"] = "monthly",
) -> dict[str, float]:
    """Convenience path for Annex D cooling gain utilization.

    Uses Eq. (60) for the cooling heat-balance ratio, Eq. (62) for the time
    constant, Eq. (61) for the numerical parameter, Table 10 for reference
    parameters, then the Annex D.4 analogue of Eq. (52)--(53).
    """
    gamma = eq_60_heat_balance_ratio_cooling(q_c_gn, q_c_ht)
    if gamma < 0.0:
        raise ISO13790ValueError("Annex D cooling gain utilization is not defined for gamma_c < 0")
    tau = eq_62_building_time_constant_h(cm_j_k, h_tr_adj_w_k, h_ve_adj_w_k)
    ref = table_10_cooling_reference_parameters(method)
    a_c = eq_61_numerical_parameter_cooling(ref.a0, tau, ref.tau0_h)
    eta = calc_gain_utilization_factor_cooling_alternative(gamma, a_c)
    return {"gamma_c": gamma, "tau_c": tau, "a_c": a_c, "eta_c_gn": eta}


def cooling_need_alternative_from_inputs(
    *,
    q_c_gn: float,
    q_c_ht: float,
    cm_j_k: float,
    h_tr_adj_w_k: float,
    h_ve_adj_w_k: float,
    method: Literal["monthly", "seasonal"] = "monthly",
) -> dict[str, float]:
    """Complete Annex D alternative monthly/seasonal cooling path.

    This function is a transparent wrapper for audit use. It returns the
    intermediate values so that the result can be compared against the standard
    Clause 7 loss-utilization formulation.
    """
    util = monthly_cooling_alternative_utilization_from_table10(
        q_c_gn=q_c_gn,
        q_c_ht=q_c_ht,
        cm_j_k=cm_j_k,
        h_tr_adj_w_k=h_tr_adj_w_k,
        h_ve_adj_w_k=h_ve_adj_w_k,
        method=method,
    )
    q_nd = eq_d1_cooling_need_alternative_mj(q_c_gn, util["eta_c_gn"])
    return {**util, "q_c_nd": q_nd}


def run_annex_d_self_checks() -> dict[str, object]:
    """Run deterministic self-checks for Annex D implementation."""
    q_gn = 200.0
    q_ht = 100.0
    gamma = q_gn / q_ht
    eta_loss = 14.0 / 15.0
    eta_gain = eq_d2_gain_utilization_from_loss_utilization(eta_loss, gamma)
    q_alt = eq_d1_cooling_need_alternative_mj(q_gn, eta_gain)
    q_loss_form = max(0.0, q_gn - eta_loss * q_ht)
    inv_eta_loss = loss_utilization_from_gain_utilization(eta_gain, gamma)
    direct_eta = calc_gain_utilization_factor_cooling_alternative(gamma_c=2.0, a_c=3.0)
    path = cooling_need_alternative_from_inputs(
        q_c_gn=200.0,
        q_c_ht=100.0,
        cm_j_k=3_600_000.0,
        h_tr_adj_w_k=60.0,
        h_ve_adj_w_k=40.0,
    )
    checks = [
        {"check": "eq_d1_non_negative_cooling_need", "pass": eq_d1_cooling_need_alternative_mj(100.0, 1.2) == 0.0},
        {"check": "eq_d2_loss_to_gain_conversion", "pass": isclose(eta_gain, 7.0 / 15.0, rel_tol=0.0, abs_tol=1e-12)},
        {"check": "inverse_gain_to_loss_conversion", "pass": isclose(inv_eta_loss, eta_loss, rel_tol=0.0, abs_tol=1e-12)},
        {"check": "alternative_equals_loss_formulation", "pass": isclose(q_alt, q_loss_form, rel_tol=0.0, abs_tol=1e-12)},
        {"check": "annex_d4_analogue_of_heating_gain_factor", "pass": isclose(direct_eta, 7.0 / 15.0, rel_tol=0.0, abs_tol=1e-12)},
        {"check": "complete_annex_d_path", "pass": path["gamma_c"] == 2.0 and path["tau_c"] == 10.0 and 0.0 <= path["q_c_nd"] <= 200.0},
    ]
    return {
        "implemented_annex_d_equation_ids": sorted(IMPLEMENTED_ANNEX_D_EQUATION_IDS),
        "implemented_annex_d_equation_count": len(IMPLEMENTED_ANNEX_D_EQUATION_IDS),
        "implemented_annex_d_table_ids": sorted(IMPLEMENTED_ANNEX_D_TABLE_IDS),
        "implemented_annex_d_table_count": len(IMPLEMENTED_ANNEX_D_TABLE_IDS),
        "checks": checks,
        "all_checks_pass": all(c["pass"] for c in checks),
        "sample_values": {
            "q_c_gn": q_gn,
            "q_c_ht": q_ht,
            "gamma_c": gamma,
            "eta_c_ls": eta_loss,
            "eta_c_gn": eta_gain,
            "q_c_nd_alternative": q_alt,
            "q_c_nd_loss_formulation": q_loss_form,
            "path": path,
        },
    }


IMPLEMENTED_ANNEX_D_EQUATION_IDS = {"EQ_D_1", "EQ_D_2"}
