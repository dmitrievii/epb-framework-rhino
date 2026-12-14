"""ISO 13790:2008 Clause 9 heat transfer by ventilation.

This module implements the equation-level content of Clause 9 in an
explicit, audit-friendly form.

Implemented source references
-----------------------------
- Clause 9.1, Table 5: calculation procedure for ventilation heat transfer
  by method type.
- Clause 9.2, Eq. (20): monthly/seasonal heat transfer by ventilation.
- Clause 9.3.1, Eq. (21): overall adjusted ventilation heat transfer
  coefficient.
- Clause 9.3.1, Eq. (22): time-average airflow rate of an airflow element.
- Clause 9.3.3.3--9.3.3.5, Eq. (23): exterior / adjacent unconditioned /
  default sunspace airflow temperature adjustment factor.
- Clause 9.3.3.5, Eq. (24): optional sunspace temperature adjustment factor.
- Clause 9.3.3.5, Eq. (25): conversion from temperature adjustment factor to
  ventilation heat-recovery efficiency.
- Clause 9.3.3.6, Eq. (26): adjustment factor for airflow from adjacent
  buildings.
- Clause 9.3.3.8, Eq. (27): adjustment factor for airflow through a heat
  recovery unit.
- Clause 9.3.3.8, Eq. (28): conversion from HRU supply temperature to HRU
  efficiency.
- Clause 9.3.3.8, Eq. (29): combined efficiency of two heat-recovery
  provisions in series.
- Clause 9.3.3.9, Eq. (30): adjustment factor after central pre-heating or
  pre-cooling.
- Clause 9.3.3.12, Eq. (31): energy need for pre-heating ventilation air.
- Clause 9.3.3.12, Eq. (32): energy need for pre-cooling ventilation air.
- Clause 9.4.3, Eq. (33): monthly/seasonal extra airflow for free cooling or
  night-time ventilation.

Notes
-----
Clause 9 delegates the determination of base airflow rates, heat-recovery
performance, ventilation-system data and some national choices to the relevant
standards named through Annex A. The functions below implement the arithmetic
explicitly present in ISO 13790 Clause 9 and keep those upstream values as
explicit inputs.
"""
from __future__ import annotations

from dataclasses import dataclass
from math import isclose, isfinite
from typing import Iterable, Literal, Mapping, Sequence

CalculationMethod = Literal["seasonal_or_monthly", "simple_hourly", "detailed_simulation"]
VentilationMode = Literal["heating", "cooling"]

AIR_HEAT_CAPACITY_BY_VOLUME_J_M3K = 1200.0


class ISO13790VentilationValueError(ValueError):
    """Raised when a Clause 9 ventilation input is outside its valid domain."""


def _finite(name: str, value: float) -> float:
    value = float(value)
    if not isfinite(value):
        raise ISO13790VentilationValueError(f"{name} must be finite, got {value!r}")
    return value


def _non_negative(name: str, value: float) -> float:
    value = _finite(name, value)
    if value < 0.0:
        raise ISO13790VentilationValueError(f"{name} must be >= 0, got {value!r}")
    return value


def _fraction_0_1(name: str, value: float) -> float:
    value = _finite(name, value)
    if not 0.0 <= value <= 1.0:
        raise ISO13790VentilationValueError(f"{name} must be in [0, 1], got {value!r}")
    return value


def _nonzero_denominator(name: str, value: float, *, abs_tol: float = 1e-12) -> float:
    value = _finite(name, value)
    if isclose(value, 0.0, abs_tol=abs_tol):
        raise ISO13790VentilationValueError(f"{name} denominator must not be zero")
    return value


@dataclass(frozen=True)
class AirFlowElement:
    """Airflow element used by ISO 13790 Eq. (21) and Eq. (22).

    Units:
    - qve_m3_s: m3/s
    - time_fraction: dimensionless, 0..1
    - bve: dimensionless temperature adjustment factor
    """

    qve_m3_s: float
    time_fraction: float = 1.0
    bve: float = 1.0
    name: str = "airflow"

    def qve_mn_m3_s(self) -> float:
        return eq_22_time_average_airflow_m3_s(self.qve_m3_s, self.time_fraction)

    def adjusted_airflow_m3_s(self) -> float:
        return _finite("bve", self.bve) * self.qve_mn_m3_s()


TABLE_5_VENTILATION_PROCEDURE: Mapping[CalculationMethod, Mapping[str, str]] = {
    "seasonal_or_monthly": {
        "total_heat_transfer_by_ventilation": "9.2",
        "ventilation_heat_transfer_coefficients": "9.3",
        "input_data_and_boundary_conditions": "9.4",
    },
    "simple_hourly": {
        "total_heat_transfer_by_ventilation": "not_applicable",
        "ventilation_heat_transfer_coefficients": "9.3",
        "input_data_and_boundary_conditions": "9.4",
    },
    "detailed_simulation": {
        "total_heat_transfer_by_ventilation": "not_applicable",
        "ventilation_heat_transfer_coefficients": "not_applicable_but_compliance_with_steady_state_properties_to_be_demonstrated",
        "input_data_and_boundary_conditions": "9.4",
    },
}


def eq_20_ventilation_heat_transfer_mj(
    h_ve_adj_w_k: float,
    theta_int_set_deg_c: float,
    theta_e_deg_c: float,
    duration_megaseconds: float,
) -> float:
    """ISO 13790:2008 Eq. (20), Clause 9.2.

    Q_ve = H_ve,adj * (theta_int,set - theta_e) * t

    Units:
    - h_ve_adj_w_k: W/K
    - theta_int_set_deg_c, theta_e_deg_c: degC
    - duration_megaseconds: Ms
    - return: MJ

    The numeric conversion is implicit: W * K * megasecond = MJ. The result
    may be negative, following the note in Clause 9.2.
    """

    h = _finite("h_ve_adj_w_k", h_ve_adj_w_k)
    theta_i = _finite("theta_int_set_deg_c", theta_int_set_deg_c)
    theta_e = _finite("theta_e_deg_c", theta_e_deg_c)
    t_ms = _non_negative("duration_megaseconds", duration_megaseconds)
    return h * (theta_i - theta_e) * t_ms


def eq_20_ventilation_heat_transfer_kwh_from_hours(
    h_ve_adj_w_k: float,
    theta_int_set_deg_c: float,
    theta_e_deg_c: float,
    duration_hours: float,
) -> float:
    """Convenience wrapper for Eq. (20) returning kWh from an hourly duration.

    This is not a separate ISO equation. It is useful where calculation
    intervals are stored in hours instead of megaseconds.
    """

    h = _finite("h_ve_adj_w_k", h_ve_adj_w_k)
    theta_i = _finite("theta_int_set_deg_c", theta_int_set_deg_c)
    theta_e = _finite("theta_e_deg_c", theta_e_deg_c)
    hours = _non_negative("duration_hours", duration_hours)
    return h * (theta_i - theta_e) * hours / 1000.0


def eq_20_heating_ventilation_heat_transfer_mj(
    h_ve_adj_w_k: float,
    theta_int_set_h_deg_c: float,
    theta_e_deg_c: float,
    duration_megaseconds: float,
) -> float:
    """Heating-mode wrapper for Eq. (20)."""

    return eq_20_ventilation_heat_transfer_mj(
        h_ve_adj_w_k=h_ve_adj_w_k,
        theta_int_set_deg_c=theta_int_set_h_deg_c,
        theta_e_deg_c=theta_e_deg_c,
        duration_megaseconds=duration_megaseconds,
    )


def eq_20_cooling_ventilation_heat_transfer_mj(
    h_ve_adj_w_k: float,
    theta_int_set_c_deg_c: float,
    theta_e_deg_c: float,
    duration_megaseconds: float,
) -> float:
    """Cooling-mode wrapper for Eq. (20)."""

    return eq_20_ventilation_heat_transfer_mj(
        h_ve_adj_w_k=h_ve_adj_w_k,
        theta_int_set_deg_c=theta_int_set_c_deg_c,
        theta_e_deg_c=theta_e_deg_c,
        duration_megaseconds=duration_megaseconds,
    )


def eq_21_overall_ventilation_heat_transfer_coefficient_w_k(
    airflow_elements: Sequence[AirFlowElement] = (),
    rho_a_c_a_j_m3k: float = AIR_HEAT_CAPACITY_BY_VOLUME_J_M3K,
) -> float:
    """ISO 13790:2008 Eq. (21), Clause 9.3.1.

    H_ve,adj = rho_a * c_a * sum_k(b_ve,k * q_ve,k,mn)

    The airflow element's q_ve,k,mn is calculated by Eq. (22). The adjusted
    sum may be negative only if a user deliberately supplies a negative b_ve,k;
    this is permitted for formula transparency but should be reviewed carefully.
    """

    rho_c = _non_negative("rho_a_c_a_j_m3k", rho_a_c_a_j_m3k)
    adjusted_flow = sum(element.adjusted_airflow_m3_s() for element in airflow_elements)
    return rho_c * adjusted_flow


def eq_21_from_numeric_terms_w_k(
    qve_m3_s: Sequence[float],
    bve: Sequence[float] | None = None,
    time_fraction: Sequence[float] | None = None,
    rho_a_c_a_j_m3k: float = AIR_HEAT_CAPACITY_BY_VOLUME_J_M3K,
) -> float:
    """Numeric-list convenience wrapper for ISO 13790 Eq. (21) + Eq. (22)."""

    n = len(qve_m3_s)
    if bve is None:
        bve = [1.0] * n
    if time_fraction is None:
        time_fraction = [1.0] * n
    if not (len(bve) == len(time_fraction) == n):
        raise ISO13790VentilationValueError("qve_m3_s, bve and time_fraction must have equal length")
    elements = tuple(
        AirFlowElement(qve_m3_s=q, bve=b, time_fraction=f, name=f"airflow_{i}")
        for i, (q, b, f) in enumerate(zip(qve_m3_s, bve, time_fraction))
    )
    return eq_21_overall_ventilation_heat_transfer_coefficient_w_k(elements, rho_a_c_a_j_m3k)


def eq_22_time_average_airflow_m3_s(qve_k_m3_s: float, fve_t_k: float) -> float:
    """ISO 13790:2008 Eq. (22), Clause 9.3.1.

    q_ve,k,mn = f_ve,t,k * q_ve,k
    """

    q = _non_negative("qve_k_m3_s", qve_k_m3_s)
    f = _fraction_0_1("fve_t_k", fve_t_k)
    return f * q


def eq_23_bve_exterior_or_unconditioned() -> float:
    """ISO 13790:2008 Eq. (23), Clauses 9.3.3.3--9.3.3.5.

    Temperature adjustment factor for exterior airflow, adjacent
    unconditioned-space airflow, and the default adjacent-sunspace route.
    """

    return 1.0


def eq_24_bve_sunspace_from_transmission_factor(b_tr_x: float) -> float:
    """ISO 13790:2008 Eq. (24), Clause 9.3.3.5.

    b_ve,k = b_tr,x, when the heating-season airflow enters via the adjacent
    sunspace and this use is demonstrated.
    """

    return _finite("b_tr_x", b_tr_x)


def eq_25_ventilation_heat_recovery_efficiency_from_bve(bve_k: float) -> float:
    """ISO 13790:2008 Eq. (25), Clause 9.3.3.5.

    eta_ve,k = 1 - b_ve,k
    """

    return 1.0 - _finite("bve_k", bve_k)


def eq_26_bve_from_supply_temperature(
    theta_int_set_deg_c: float,
    theta_sup_k_deg_c: float,
    theta_e_deg_c: float,
) -> float:
    """ISO 13790:2008 Eq. (26), Clause 9.3.3.6.

    b_ve,k = (theta_int,set - theta_sup,k) / (theta_int,set - theta_e)

    Used for airflow from adjacent buildings. Eq. (30) has the same algebraic
    form for central pre-heating or pre-cooling and is implemented separately
    for audit traceability.
    """

    theta_i = _finite("theta_int_set_deg_c", theta_int_set_deg_c)
    theta_sup = _finite("theta_sup_k_deg_c", theta_sup_k_deg_c)
    theta_e = _finite("theta_e_deg_c", theta_e_deg_c)
    denom = _nonzero_denominator("theta_int_set_deg_c - theta_e_deg_c", theta_i - theta_e)
    return (theta_i - theta_sup) / denom


def eq_27_bve_heat_recovery_unit(fve_frac_k: float, eta_hru: float) -> float:
    """ISO 13790:2008 Eq. (27), Clause 9.3.3.8.

    b_ve,k = 1 - f_ve,frac,k * eta_hru
    """

    f = _fraction_0_1("fve_frac_k", fve_frac_k)
    eta = _finite("eta_hru", eta_hru)
    return 1.0 - f * eta


def eq_28_hru_efficiency_from_supply_temperature(
    theta_sup_k_deg_c: float,
    theta_e_deg_c: float,
    theta_int_set_deg_c: float,
) -> float:
    """ISO 13790:2008 Eq. (28), Clause 9.3.3.8.

    eta_hru = (theta_sup,k - theta_e) / (theta_int,set - theta_e)
    """

    theta_sup = _finite("theta_sup_k_deg_c", theta_sup_k_deg_c)
    theta_e = _finite("theta_e_deg_c", theta_e_deg_c)
    theta_i = _finite("theta_int_set_deg_c", theta_int_set_deg_c)
    denom = _nonzero_denominator("theta_int_set_deg_c - theta_e_deg_c", theta_i - theta_e)
    return (theta_sup - theta_e) / denom


def eq_29_combined_heat_recovery_efficiency(eta_ve_k1: float, eta_ve_k2: float) -> float:
    """ISO 13790:2008 Eq. (29), Clause 9.3.3.8.

    eta_ve,k = eta_ve,k1 + eta_ve,k2 - eta_ve,k1 * eta_ve,k2
    """

    eta1 = _finite("eta_ve_k1", eta_ve_k1)
    eta2 = _finite("eta_ve_k2", eta_ve_k2)
    return eta1 + eta2 - eta1 * eta2


def eq_30_bve_central_preheat_or_precool(
    theta_int_set_deg_c: float,
    theta_sup_k_deg_c: float,
    theta_e_deg_c: float,
) -> float:
    """ISO 13790:2008 Eq. (30), Clause 9.3.3.9.

    b_ve,k = (theta_int,set - theta_sup,k) / (theta_int,set - theta_e)
    """

    return eq_26_bve_from_supply_temperature(
        theta_int_set_deg_c=theta_int_set_deg_c,
        theta_sup_k_deg_c=theta_sup_k_deg_c,
        theta_e_deg_c=theta_e_deg_c,
    )


def eq_31_preheating_energy_need_mj(
    qve_k_m3_s: float,
    fve_t_k: float,
    theta_sup_k_deg_c: float,
    theta_e_deg_c: float,
    duration_megaseconds: float,
    rho_a_c_a_j_m3k: float = AIR_HEAT_CAPACITY_BY_VOLUME_J_M3K,
) -> float:
    """ISO 13790:2008 Eq. (31), Clause 9.3.3.12.

    Q_V,pre-heat = rho_a*c_a*f_ve,t,k*q_ve,k*(theta_sup,k - theta_e)*t
    """

    rho_c = _non_negative("rho_a_c_a_j_m3k", rho_a_c_a_j_m3k)
    q = _non_negative("qve_k_m3_s", qve_k_m3_s)
    f = _fraction_0_1("fve_t_k", fve_t_k)
    theta_sup = _finite("theta_sup_k_deg_c", theta_sup_k_deg_c)
    theta_e = _finite("theta_e_deg_c", theta_e_deg_c)
    t_ms = _non_negative("duration_megaseconds", duration_megaseconds)
    return rho_c * f * q * (theta_sup - theta_e) * t_ms


def eq_32_precooling_energy_need_mj(
    qve_k_m3_s: float,
    fve_t_k: float,
    theta_e_deg_c: float,
    theta_sup_k_deg_c: float,
    duration_megaseconds: float,
    rho_a_c_a_j_m3k: float = AIR_HEAT_CAPACITY_BY_VOLUME_J_M3K,
) -> float:
    """ISO 13790:2008 Eq. (32), Clause 9.3.3.12.

    Q_V,pre-cool = rho_a*c_a*f_ve,t,k*q_ve,k*(theta_e - theta_sup,k)*t
    """

    rho_c = _non_negative("rho_a_c_a_j_m3k", rho_a_c_a_j_m3k)
    q = _non_negative("qve_k_m3_s", qve_k_m3_s)
    f = _fraction_0_1("fve_t_k", fve_t_k)
    theta_e = _finite("theta_e_deg_c", theta_e_deg_c)
    theta_sup = _finite("theta_sup_k_deg_c", theta_sup_k_deg_c)
    t_ms = _non_negative("duration_megaseconds", duration_megaseconds)
    return rho_c * f * q * (theta_e - theta_sup) * t_ms


def eq_33_extra_airflow_free_cooling_m3_s(
    cve_eff_extra: float,
    fve_t_extra: float,
    qve_extra_m3_s: float,
) -> float:
    """ISO 13790:2008 Eq. (33), Clause 9.4.3.

    q_ve,extra,mn = c_ve,eff,extra * f_ve,t,extra * q_ve,extra
    """

    c_eff = _non_negative("cve_eff_extra", cve_eff_extra)
    f = _fraction_0_1("fve_t_extra", fve_t_extra)
    q = _non_negative("qve_extra_m3_s", qve_extra_m3_s)
    return c_eff * f * q


def airflow_element_from_hru(
    qve_m3_s: float,
    time_fraction: float,
    fve_frac_k: float,
    eta_hru: float,
    name: str = "hru_airflow",
) -> AirFlowElement:
    """Convenience constructor for an airflow element using Eq. (27)."""

    return AirFlowElement(
        qve_m3_s=qve_m3_s,
        time_fraction=time_fraction,
        bve=eq_27_bve_heat_recovery_unit(fve_frac_k=fve_frac_k, eta_hru=eta_hru),
        name=name,
    )


def calculate_monthly_or_seasonal_ventilation_bundle(
    airflow_elements: Sequence[AirFlowElement],
    theta_int_set_deg_c: float,
    theta_e_deg_c: float,
    duration_megaseconds: float,
    rho_a_c_a_j_m3k: float = AIR_HEAT_CAPACITY_BY_VOLUME_J_M3K,
) -> dict[str, float]:
    """Convenience path through Eq. (21) and Eq. (20)."""

    h_ve_adj = eq_21_overall_ventilation_heat_transfer_coefficient_w_k(
        airflow_elements=airflow_elements,
        rho_a_c_a_j_m3k=rho_a_c_a_j_m3k,
    )
    return {
        "H_ve_adj_w_k": h_ve_adj,
        "Q_ve_MJ": eq_20_ventilation_heat_transfer_mj(
            h_ve_adj_w_k=h_ve_adj,
            theta_int_set_deg_c=theta_int_set_deg_c,
            theta_e_deg_c=theta_e_deg_c,
            duration_megaseconds=duration_megaseconds,
        ),
    }


IMPLEMENTED_CLAUSE_9_EQUATION_IDS = {
    "EQ_20", "EQ_21", "EQ_22", "EQ_23", "EQ_24", "EQ_25", "EQ_26",
    "EQ_27", "EQ_28", "EQ_29", "EQ_30", "EQ_31", "EQ_32", "EQ_33",
}
IMPLEMENTED_CLAUSE_9_TABLE_IDS = {"TBL_5"}


def run_clause_9_self_checks() -> dict[str, object]:
    """Run deterministic equation-consistency checks for Clause 9."""

    qve_mj = eq_20_ventilation_heat_transfer_mj(100.0, 20.0, 5.0, 2.592)
    qve_kwh = eq_20_ventilation_heat_transfer_kwh_from_hours(100.0, 20.0, 5.0, 720.0)
    q_mn = eq_22_time_average_airflow_m3_s(0.2, 0.5)
    h_ve = eq_21_from_numeric_terms_w_k(qve_m3_s=[0.2, 0.1], bve=[1.0, 0.5], time_fraction=[0.5, 1.0])
    b_adj = eq_26_bve_from_supply_temperature(20.0, 10.0, 0.0)
    b_hru = eq_27_bve_heat_recovery_unit(0.8, 0.75)
    eta_hru = eq_28_hru_efficiency_from_supply_temperature(15.0, 0.0, 20.0)
    eta_comb = eq_29_combined_heat_recovery_efficiency(0.5, 0.4)
    b_pre = eq_30_bve_central_preheat_or_precool(20.0, 15.0, 0.0)
    q_preheat = eq_31_preheating_energy_need_mj(0.2, 0.5, 10.0, 0.0, 2.592)
    q_precool = eq_32_precooling_energy_need_mj(0.2, 0.5, 30.0, 15.0, 2.592)
    q_extra = eq_33_extra_airflow_free_cooling_m3_s(0.8, 0.25, 0.4)
    bundle = calculate_monthly_or_seasonal_ventilation_bundle(
        airflow_elements=(AirFlowElement(0.2, 0.5, 1.0), AirFlowElement(0.1, 1.0, 0.5)),
        theta_int_set_deg_c=20.0,
        theta_e_deg_c=5.0,
        duration_megaseconds=2.592,
    )
    checks = [
        {"check": "table_5_monthly_route", "pass": TABLE_5_VENTILATION_PROCEDURE["seasonal_or_monthly"]["total_heat_transfer_by_ventilation"] == "9.2"},
        {"check": "table_5_simple_hourly_no_qve", "pass": TABLE_5_VENTILATION_PROCEDURE["simple_hourly"]["total_heat_transfer_by_ventilation"] == "not_applicable"},
        {"check": "eq_20_mj", "pass": abs(qve_mj - 3888.0) < 1e-9},
        {"check": "eq_20_kwh_wrapper", "pass": abs(qve_kwh - 1080.0) < 1e-9},
        {"check": "eq_21_adjusted_hve", "pass": abs(h_ve - 180.0) < 1e-12},
        {"check": "eq_22_time_average_airflow", "pass": abs(q_mn - 0.1) < 1e-12},
        {"check": "eq_23_default_bve", "pass": eq_23_bve_exterior_or_unconditioned() == 1.0},
        {"check": "eq_24_sunspace_bve", "pass": abs(eq_24_bve_sunspace_from_transmission_factor(0.7) - 0.7) < 1e-12},
        {"check": "eq_25_eta_from_bve", "pass": abs(eq_25_ventilation_heat_recovery_efficiency_from_bve(0.3) - 0.7) < 1e-12},
        {"check": "eq_26_adjacent_building_bve", "pass": abs(b_adj - 0.5) < 1e-12},
        {"check": "eq_27_hru_bve", "pass": abs(b_hru - 0.4) < 1e-12},
        {"check": "eq_28_hru_efficiency", "pass": abs(eta_hru - 0.75) < 1e-12},
        {"check": "eq_29_combined_efficiency", "pass": abs(eta_comb - 0.7) < 1e-12},
        {"check": "eq_30_preheat_precool_bve", "pass": abs(b_pre - 0.25) < 1e-12},
        {"check": "eq_31_preheat_energy", "pass": abs(q_preheat - 3110.4) < 1e-9},
        {"check": "eq_32_precool_energy", "pass": abs(q_precool - 4665.6) < 1e-9},
        {"check": "eq_33_extra_airflow", "pass": abs(q_extra - 0.08) < 1e-12},
        {"check": "ventilation_bundle", "pass": abs(bundle["H_ve_adj_w_k"] - 180.0) < 1e-12 and abs(bundle["Q_ve_MJ"] - 6998.4) < 1e-9},
    ]
    return {
        "implemented_clause_9_equation_ids": sorted(IMPLEMENTED_CLAUSE_9_EQUATION_IDS),
        "implemented_clause_9_equation_count": len(IMPLEMENTED_CLAUSE_9_EQUATION_IDS),
        "implemented_clause_9_table_ids": sorted(IMPLEMENTED_CLAUSE_9_TABLE_IDS),
        "implemented_clause_9_table_count": len(IMPLEMENTED_CLAUSE_9_TABLE_IDS),
        "checks": checks,
        "all_checks_pass": all(c["pass"] for c in checks),
        "sample_values": {
            "eq_20_q_ve_mj": qve_mj,
            "eq_20_q_ve_kwh_wrapper": qve_kwh,
            "eq_21_h_ve_adj_w_k": h_ve,
            "eq_22_qve_mn_m3_s": q_mn,
            "eq_26_bve_adjacent_building": b_adj,
            "eq_27_bve_hru": b_hru,
            "eq_28_eta_hru": eta_hru,
            "eq_29_eta_combined": eta_comb,
            "eq_30_bve_preheat_precool": b_pre,
            "eq_31_preheat_mj": q_preheat,
            "eq_32_precool_mj": q_precool,
            "eq_33_extra_airflow_m3_s": q_extra,
            "ventilation_bundle": bundle,
        },
    }
