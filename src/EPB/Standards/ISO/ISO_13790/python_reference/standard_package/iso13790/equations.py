"""Reference equation functions for ISO 13790:2008.

Important
---------
This is not yet a complete implementation of ISO 13790. The module implements
only the equations that have passed the first transcription/logic pass. All other
equation IDs are represented in the audit inventory and must be transcribed and
reviewed before being used as normative code.

Implemented source references currently include:
- Eq. (1), (2): area-weighted heating/cooling set-point temperatures, Clause 6.3.3.1.1
- Eq. (3), (5), (7), (8): monthly/seasonal energy need primitives, Clause 7.2.1
- Eq. (9): coupling conductance H_tr,is, Clause 7.2.2.2
- Eq. (16)--(19): Clause 8 heat transfer by transmission
- Eq. (20)--(33): Clause 9 heat transfer by ventilation
- Eq. (34)--(39): Clause 10 internal heat gains
- Eq. (40)--(51): Clause 11 solar heat gains
- Eq. (52)--(66): Clause 12 dynamic parameters
- Eq. (67)--(72): Clause 13 indoor conditions
- Eq. (73)--(78): Clause 14 energy use for space heating and cooling
- Eq. (4), (6), (10)--(15): Clause 7 completion: intermittent dispatch and season length
- Annex D Eq. (D.1)--(D.2): alternative monthly cooling formulation
- Annex E Eq. (E.1)--(E.21): special elements
- Annex F Table F.1 and climate-data input contracts
- Annex G Eq. (G.1)--(G.7) and Tables G.1--G.12: simplified methods and standard input data
- Annex I Eq. (I.1)--(I.28): utilization-factor derivations and degree-day contrast
- Annex A Table A.1: parallel routes in normative references
- Clause 15: report schemas and dynamic-method reporting decomposition helpers
- Annex H Table H.1 and accuracy/validation diagnostic helpers (informative, no numbered equations)
- Annex K flow-chart metadata and balance-reporting helpers (informative, no numbered equations)
- Annex J monthly validation arithmetic using Tables J.4 and J.5
"""
from __future__ import annotations
from dataclasses import dataclass
from math import isfinite
from typing import Sequence

from .annex_c import IMPLEMENTED_ANNEX_C_IDS
from .dynamic_parameters import IMPLEMENTED_CLAUSE_12_EQUATION_IDS
from .transmission import IMPLEMENTED_CLAUSE_8_EQUATION_IDS
from .ventilation import IMPLEMENTED_CLAUSE_9_EQUATION_IDS
from .internal_gains import IMPLEMENTED_CLAUSE_10_EQUATION_IDS
from .solar_gains import IMPLEMENTED_CLAUSE_11_EQUATION_IDS
from .indoor_conditions import IMPLEMENTED_CLAUSE_13_EQUATION_IDS
from .energy_use import IMPLEMENTED_CLAUSE_14_EQUATION_IDS
from .energy_need import IMPLEMENTED_CLAUSE_7_EQUATION_IDS
from .boundaries_zones import IMPLEMENTED_CLAUSE_6_EQUATION_IDS
from .annex_b import IMPLEMENTED_ANNEX_B_EQUATION_IDS
from .annex_d import IMPLEMENTED_ANNEX_D_EQUATION_IDS
from .annex_e import IMPLEMENTED_ANNEX_E_EQUATION_IDS
from .annex_f import IMPLEMENTED_ANNEX_F_EQUATION_IDS
from .annex_g import IMPLEMENTED_ANNEX_G_EQUATION_IDS
from .annex_i import IMPLEMENTED_ANNEX_I_EQUATION_IDS
from .annex_a import IMPLEMENTED_ANNEX_A_EQUATION_IDS
from .reporting import IMPLEMENTED_CLAUSE_15_EQUATION_IDS
from .annex_h import IMPLEMENTED_ANNEX_H_EQUATION_IDS
from .annex_k import IMPLEMENTED_ANNEX_K_EQUATION_IDS


def _require_finite(name: str, value: float) -> None:
    if not isfinite(value):
        raise ValueError(f"{name} must be finite, got {value!r}")


def _require_non_negative(name: str, value: float) -> None:
    _require_finite(name, value)
    if value < 0:
        raise ValueError(f"{name} must be non-negative, got {value!r}")


def area_weighted_mean(values: Sequence[float], areas_m2: Sequence[float]) -> float:
    """Generic area-weighted mean helper for ISO 13790 Eq. (1)/(2).

    Parameters
    ----------
    values:
        Values to average, e.g. set-point temperatures in degC.
    areas_m2:
        Corresponding conditioned floor areas in m2.
    """
    if len(values) != len(areas_m2) or not values:
        raise ValueError("values and areas_m2 must have equal non-zero length")
    denominator = 0.0
    numerator = 0.0
    for i, (v, a) in enumerate(zip(values, areas_m2)):
        _require_finite(f"values[{i}]", float(v))
        _require_non_negative(f"areas_m2[{i}]", float(a))
        numerator += float(v) * float(a)
        denominator += float(a)
    if denominator <= 0:
        raise ValueError("sum of areas_m2 must be > 0")
    return numerator / denominator


def eq_1_heating_setpoint_degC(theta_int_s_H_set_degC: Sequence[float], area_f_s_m2: Sequence[float]) -> float:
    """ISO 13790:2008 Eq. (1), Clause 6.3.3.1.1.

    Area-weighted set-point temperature for heating of a single-zone model.
    """
    return area_weighted_mean(theta_int_s_H_set_degC, area_f_s_m2)


def eq_2_cooling_setpoint_degC(theta_int_s_C_set_degC: Sequence[float], area_f_s_m2: Sequence[float]) -> float:
    """ISO 13790:2008 Eq. (2), Clause 6.3.3.1.1.

    Area-weighted set-point temperature for cooling of a single-zone model.
    """
    return area_weighted_mean(theta_int_s_C_set_degC, area_f_s_m2)


def eq_3_heating_need_continuous(q_h_ht: float, eta_h_gn: float, q_h_gn: float) -> float:
    """ISO 13790:2008 Eq. (3), Clause 7.2.1.1.

    Q_H,nd,cont = Q_H,ht - eta_H,gn * Q_H,gn

    Units are inherited from q_h_ht and q_h_gn. Use MJ for strict standard text,
    or kWh for Annex J table arithmetic, but do not mix units.
    """
    _require_finite("q_h_ht", q_h_ht); _require_finite("eta_h_gn", eta_h_gn); _require_finite("q_h_gn", q_h_gn)
    return max(0.0, q_h_ht - eta_h_gn * q_h_gn)


def eq_5_cooling_need_continuous(q_c_gn: float, eta_c_ls: float, q_c_ht: float) -> float:
    """ISO 13790:2008 Eq. (5), Clause 7.2.1.2.

    Q_C,nd,cont = Q_C,gn - eta_C,ls * Q_C,ht

    Units are inherited from q_c_gn and q_c_ht. Use MJ for strict standard text,
    or kWh for Annex J table arithmetic, but do not mix units.
    """
    _require_finite("q_c_gn", q_c_gn); _require_finite("eta_c_ls", eta_c_ls); _require_finite("q_c_ht", q_c_ht)
    return max(0.0, q_c_gn - eta_c_ls * q_c_ht)


def eq_7_total_heat_transfer(q_tr: float, q_ve: float) -> float:
    """ISO 13790:2008 Eq. (7), Clause 7.2.1.3.

    Q_ht = Q_tr + Q_ve
    """
    _require_finite("q_tr", q_tr); _require_finite("q_ve", q_ve)
    return q_tr + q_ve


def eq_8_total_heat_gains(q_int: float, q_sol: float) -> float:
    """ISO 13790:2008 Eq. (8), Clause 7.2.1.3.

    Q_gn = Q_int + Q_sol
    """
    _require_finite("q_int", q_int); _require_finite("q_sol", q_sol)
    return q_int + q_sol


def eq_9_h_tr_is_w_per_k(h_is_w_m2k: float, a_tot_m2: float) -> float:
    """ISO 13790:2008 Eq. (9), Clause 7.2.2.2.

    H_tr,is = h_is * A_tot
    """
    _require_non_negative("h_is_w_m2k", h_is_w_m2k); _require_non_negative("a_tot_m2", a_tot_m2)
    return h_is_w_m2k * a_tot_m2


def simple_hourly_heat_flow_to_w(q_mj_per_hour: float) -> float:
    """Conversion noted in Clause 7.2.2.1: Q [MJ per hour] = Phi [W] * 0.036."""
    _require_finite("q_mj_per_hour", q_mj_per_hour)
    return q_mj_per_hour / 0.036


def simple_hourly_w_to_energy_mj(phi_w: float) -> float:
    """Conversion noted in Clause 7.2.2.1: Q [MJ per hour] = Phi [W] * 0.036."""
    _require_finite("phi_w", phi_w)
    return phi_w * 0.036


def annex_j_monthly_heating_need_from_table(q_h_tr_kwh: float, q_h_ve_kwh: float, q_h_sol_kwh: float, q_h_int_kwh: float, eta_h_gn: float, a_red_h: float) -> float:
    """Annex J Table J.4 arithmetic path through Eq. (7), Eq. (8), Eq. (3) and intermittency reduction.

    The standard's intermittent procedure is broader than this helper. This helper is intentionally
    limited to reproducing the Annex J table arithmetic, where a_red,H is provided in the table.
    """
    q_ht = eq_7_total_heat_transfer(q_h_tr_kwh, q_h_ve_kwh)
    q_gn = eq_8_total_heat_gains(q_h_int_kwh, q_h_sol_kwh)
    return max(0.0, a_red_h * eq_3_heating_need_continuous(q_ht, eta_h_gn, q_gn))


def annex_j_monthly_cooling_need_from_table(q_c_tr_kwh: float, q_c_ve_kwh: float, q_c_sol_kwh: float, q_c_int_kwh: float, eta_c_ls: float, a_red_c: float) -> float:
    """Annex J Table J.5 arithmetic path through Eq. (7), Eq. (8), Eq. (5) and intermittency reduction.

    The standard's intermittent procedure is broader than this helper. This helper is intentionally
    limited to reproducing the Annex J table arithmetic, where a_red,C is provided in the table.
    """
    q_ht = eq_7_total_heat_transfer(q_c_tr_kwh, q_c_ve_kwh)
    q_gn = eq_8_total_heat_gains(q_c_int_kwh, q_c_sol_kwh)
    return max(0.0, a_red_c * eq_5_cooling_need_continuous(q_gn, eta_c_ls, q_ht))


IMPLEMENTED_EQUATION_IDS = {
    "EQ_1", "EQ_2", "EQ_3", "EQ_5", "EQ_7", "EQ_8", "EQ_9",
    "ANNEX_J_TABLE_J4_ARITHMETIC", "ANNEX_J_TABLE_J5_ARITHMETIC",
} | IMPLEMENTED_CLAUSE_6_EQUATION_IDS | IMPLEMENTED_CLAUSE_7_EQUATION_IDS | IMPLEMENTED_CLAUSE_8_EQUATION_IDS | IMPLEMENTED_CLAUSE_9_EQUATION_IDS | IMPLEMENTED_CLAUSE_10_EQUATION_IDS | IMPLEMENTED_CLAUSE_11_EQUATION_IDS | IMPLEMENTED_ANNEX_C_IDS | IMPLEMENTED_CLAUSE_12_EQUATION_IDS | IMPLEMENTED_CLAUSE_13_EQUATION_IDS | IMPLEMENTED_CLAUSE_14_EQUATION_IDS | IMPLEMENTED_CLAUSE_15_EQUATION_IDS | IMPLEMENTED_ANNEX_A_EQUATION_IDS | IMPLEMENTED_ANNEX_B_EQUATION_IDS | IMPLEMENTED_ANNEX_D_EQUATION_IDS | IMPLEMENTED_ANNEX_E_EQUATION_IDS | IMPLEMENTED_ANNEX_F_EQUATION_IDS | IMPLEMENTED_ANNEX_G_EQUATION_IDS | IMPLEMENTED_ANNEX_I_EQUATION_IDS | IMPLEMENTED_ANNEX_H_EQUATION_IDS | IMPLEMENTED_ANNEX_K_EQUATION_IDS
