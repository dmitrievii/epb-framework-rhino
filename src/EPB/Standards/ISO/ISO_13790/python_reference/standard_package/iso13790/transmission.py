"""ISO 13790:2008 Clause 8 heat transfer by transmission.

This module implements the equation-level content of Clause 8 in an
explicit, audit-friendly form.

Implemented source references
-----------------------------
- Clause 8.1, Table 4: calculation procedure for thermal transmission heat
  transfer by method type.
- Clause 8.2, Eq. (16): monthly/seasonal heat transfer by transmission.
- Clause 8.3.1, Eq. (17): overall adjusted transmission heat transfer
  coefficient.
- Clause 8.3.1, Eq. (18): component/path transmission heat transfer
  coefficient including area terms and thermal bridges.
- Clause 8.3.2.2.1, Eq. (19): reduced window U-value due to nocturnal
  insulation/shutters for monthly or seasonal method.

Notes
-----
Clause 8 delegates several underlying physical properties to ISO 13789,
ISO 10077-1, ISO 13370 and the relevant standards named through Annex A.
The functions below therefore do not attempt to recreate those referenced
standards. They implement the arithmetic explicitly present in ISO 13790
Clause 8 and keep any upstream external-standard values as explicit inputs.
"""
from __future__ import annotations

from dataclasses import dataclass
from math import isfinite
from typing import Iterable, Literal, Mapping, Sequence

CalculationMethod = Literal["seasonal_or_monthly", "simple_hourly", "detailed_simulation"]
TransmissionMode = Literal["heating", "cooling"]


class ISO13790TransmissionValueError(ValueError):
    """Raised when a Clause 8 transmission input is outside its valid domain."""


def _finite(name: str, value: float) -> float:
    value = float(value)
    if not isfinite(value):
        raise ISO13790TransmissionValueError(f"{name} must be finite, got {value!r}")
    return value


def _non_negative(name: str, value: float) -> float:
    value = _finite(name, value)
    if value < 0.0:
        raise ISO13790TransmissionValueError(f"{name} must be >= 0, got {value!r}")
    return value


def _fraction_0_1(name: str, value: float) -> float:
    value = _finite(name, value)
    if not 0.0 <= value <= 1.0:
        raise ISO13790TransmissionValueError(f"{name} must be in [0, 1], got {value!r}")
    return value


@dataclass(frozen=True)
class AreaUValueTerm:
    """Area-related transmission term A_i * U_i.

    Units:
    - area_m2: m2
    - u_w_m2k: W/(m2 K)
    - contribution: W/K
    """

    area_m2: float
    u_w_m2k: float

    def contribution_w_k(self) -> float:
        return _non_negative("area_m2", self.area_m2) * _non_negative("u_w_m2k", self.u_w_m2k)


@dataclass(frozen=True)
class LinearThermalBridgeTerm:
    """Linear thermal bridge term l_k * Psi_k.

    Units:
    - length_m: m
    - psi_w_mk: W/(m K)
    - contribution: W/K
    """

    length_m: float
    psi_w_mk: float

    def contribution_w_k(self) -> float:
        return _non_negative("length_m", self.length_m) * _finite("psi_w_mk", self.psi_w_mk)


@dataclass(frozen=True)
class TransmissionPathTerms:
    """Terms used by ISO 13790 Eq. (18) for one transmission path.

    The same structure is used for H_D, H_g, H_U and H_A. The adjustment
    factor b_tr_x is explicit because Clause 8 states that the factor adjusts
    the coefficient instead of the temperature difference.
    """

    b_tr_x: float = 1.0
    area_terms: tuple[AreaUValueTerm, ...] = ()
    linear_bridge_terms: tuple[LinearThermalBridgeTerm, ...] = ()
    point_chi_w_k: tuple[float, ...] = ()

    def h_x_w_k(self) -> float:
        return eq_18_transmission_path_coefficient_w_k(
            b_tr_x=self.b_tr_x,
            area_terms=self.area_terms,
            linear_bridge_terms=self.linear_bridge_terms,
            point_chi_w_k=self.point_chi_w_k,
        )


TABLE_4_THERMAL_TRANSMISSION_PROCEDURE: Mapping[CalculationMethod, Mapping[str, str]] = {
    "seasonal_or_monthly": {
        "total_heat_transfer_by_transmission": "8.2",
        "transmission_heat_transfer_coefficients": "8.3",
        "input_data_and_boundary_conditions": "8.4",
    },
    "simple_hourly": {
        "total_heat_transfer_by_transmission": "not_applicable",
        "transmission_heat_transfer_coefficients": "8.3",
        "input_data_and_boundary_conditions": "8.4",
    },
    "detailed_simulation": {
        "total_heat_transfer_by_transmission": "not_applicable_but_compliance_with_steady_state_properties_to_be_demonstrated",
        "transmission_heat_transfer_coefficients": "not_applicable_but_compliance_with_steady_state_properties_to_be_demonstrated",
        "input_data_and_boundary_conditions": "8.4",
    },
}


def eq_16_transmission_heat_transfer_mj(
    h_tr_adj_w_k: float,
    theta_int_set_deg_c: float,
    theta_e_deg_c: float,
    duration_megaseconds: float,
) -> float:
    """ISO 13790:2008 Eq. (16), Clause 8.2.

    Q_tr = H_tr,adj * (theta_int,set - theta_e) * t

    Units:
    - h_tr_adj_w_k: W/K
    - theta_int_set_deg_c, theta_e_deg_c: degC
    - duration_megaseconds: Ms
    - return: MJ

    The numeric conversion is implicit: W * K/K * megasecond = MJ.
    The result may be negative when the external temperature is above the
    internal set-point temperature, as noted in Clause 8.2.
    """

    h = _non_negative("h_tr_adj_w_k", h_tr_adj_w_k)
    theta_i = _finite("theta_int_set_deg_c", theta_int_set_deg_c)
    theta_e = _finite("theta_e_deg_c", theta_e_deg_c)
    t_ms = _non_negative("duration_megaseconds", duration_megaseconds)
    return h * (theta_i - theta_e) * t_ms


def eq_16_transmission_heat_transfer_kwh_from_hours(
    h_tr_adj_w_k: float,
    theta_int_set_deg_c: float,
    theta_e_deg_c: float,
    duration_hours: float,
) -> float:
    """Convenience wrapper for Eq. (16) returning kWh from an hourly duration.

    This is not a separate ISO equation. It is useful for software workflows
    where the calculation interval is stored in hours instead of megaseconds.
    """

    h = _non_negative("h_tr_adj_w_k", h_tr_adj_w_k)
    theta_i = _finite("theta_int_set_deg_c", theta_int_set_deg_c)
    theta_e = _finite("theta_e_deg_c", theta_e_deg_c)
    hours = _non_negative("duration_hours", duration_hours)
    return h * (theta_i - theta_e) * hours / 1000.0


def eq_16_heating_transmission_heat_transfer_mj(
    h_tr_adj_w_k: float,
    theta_int_set_h_deg_c: float,
    theta_e_deg_c: float,
    duration_megaseconds: float,
) -> float:
    """Heating-mode wrapper for Eq. (16)."""

    return eq_16_transmission_heat_transfer_mj(
        h_tr_adj_w_k=h_tr_adj_w_k,
        theta_int_set_deg_c=theta_int_set_h_deg_c,
        theta_e_deg_c=theta_e_deg_c,
        duration_megaseconds=duration_megaseconds,
    )


def eq_16_cooling_transmission_heat_transfer_mj(
    h_tr_adj_w_k: float,
    theta_int_set_c_deg_c: float,
    theta_e_deg_c: float,
    duration_megaseconds: float,
) -> float:
    """Cooling-mode wrapper for Eq. (16)."""

    return eq_16_transmission_heat_transfer_mj(
        h_tr_adj_w_k=h_tr_adj_w_k,
        theta_int_set_deg_c=theta_int_set_c_deg_c,
        theta_e_deg_c=theta_e_deg_c,
        duration_megaseconds=duration_megaseconds,
    )


def eq_17_overall_transmission_heat_transfer_coefficient_w_k(
    h_d_w_k: float,
    h_g_w_k: float,
    h_u_w_k: float,
    h_a_w_k: float,
) -> float:
    """ISO 13790:2008 Eq. (17), Clause 8.3.1.

    H_tr,adj = H_D + H_g + H_U + H_A
    """

    return (
        _non_negative("h_d_w_k", h_d_w_k)
        + _non_negative("h_g_w_k", h_g_w_k)
        + _non_negative("h_u_w_k", h_u_w_k)
        + _non_negative("h_a_w_k", h_a_w_k)
    )


def _sum_area_u_terms(area_terms: Sequence[AreaUValueTerm]) -> float:
    return sum(term.contribution_w_k() for term in area_terms)


def _sum_linear_bridge_terms(linear_bridge_terms: Sequence[LinearThermalBridgeTerm]) -> float:
    return sum(term.contribution_w_k() for term in linear_bridge_terms)


def _sum_point_bridge_terms(point_chi_w_k: Sequence[float]) -> float:
    return sum(_finite(f"point_chi_w_k[{i}]", chi) for i, chi in enumerate(point_chi_w_k))


def eq_18_transmission_path_coefficient_w_k(
    b_tr_x: float,
    area_terms: Sequence[AreaUValueTerm] = (),
    linear_bridge_terms: Sequence[LinearThermalBridgeTerm] = (),
    point_chi_w_k: Sequence[float] = (),
) -> float:
    """ISO 13790:2008 Eq. (18), Clause 8.3.1.

    H_x = b_tr,x * (sum(A_i U_i) + sum(l_k Psi_k) + sum(chi_j))

    H_x represents H_D, H_g, H_U or H_A depending on the transmission path.
    Point thermal bridge values chi_j are allowed to be signed because some
    detailed thermal-bridge libraries may use signed corrections. The resulting
    coefficient should normally be non-negative; this is checked.
    """

    b = _non_negative("b_tr_x", b_tr_x)
    base = (
        _sum_area_u_terms(tuple(area_terms))
        + _sum_linear_bridge_terms(tuple(linear_bridge_terms))
        + _sum_point_bridge_terms(tuple(point_chi_w_k))
    )
    h_x = b * base
    if h_x < 0.0:
        raise ISO13790TransmissionValueError(f"Eq. (18) produced negative H_x={h_x}; check thermal-bridge inputs")
    return h_x


def eq_18_from_numeric_terms_w_k(
    b_tr_x: float,
    area_m2: Sequence[float] = (),
    u_w_m2k: Sequence[float] = (),
    length_m: Sequence[float] = (),
    psi_w_mk: Sequence[float] = (),
    point_chi_w_k: Sequence[float] = (),
) -> float:
    """Numeric-list convenience wrapper for ISO 13790 Eq. (18)."""

    if len(area_m2) != len(u_w_m2k):
        raise ISO13790TransmissionValueError("area_m2 and u_w_m2k must have equal length")
    if len(length_m) != len(psi_w_mk):
        raise ISO13790TransmissionValueError("length_m and psi_w_mk must have equal length")
    return eq_18_transmission_path_coefficient_w_k(
        b_tr_x=b_tr_x,
        area_terms=tuple(AreaUValueTerm(a, u) for a, u in zip(area_m2, u_w_m2k)),
        linear_bridge_terms=tuple(LinearThermalBridgeTerm(l, psi) for l, psi in zip(length_m, psi_w_mk)),
        point_chi_w_k=tuple(point_chi_w_k),
    )


def eq_19_reduced_window_u_value_with_shutter_w_m2k(
    u_w_w_m2k: float,
    u_w_plus_shutter_w_m2k: float,
    f_shutter: float,
) -> float:
    """ISO 13790:2008 Eq. (19), Clause 8.3.2.2.1.

    U_w,corr = f_shut * U_w+shut + (1 - f_shut) * U_w

    This is the monthly/seasonal weighted U-value for a window with shutters.
    For the simple hourly method, Clause 8.3.2.2.2 says the appropriate U-value
    is chosen on an hourly basis; use ``select_hourly_window_u_value_w_m2k``.
    """

    u_w = _non_negative("u_w_w_m2k", u_w_w_m2k)
    u_ws = _non_negative("u_w_plus_shutter_w_m2k", u_w_plus_shutter_w_m2k)
    f = _fraction_0_1("f_shutter", f_shutter)
    return f * u_ws + (1.0 - f) * u_w


def select_hourly_window_u_value_w_m2k(
    shutter_closed: bool,
    u_w_w_m2k: float,
    u_w_plus_shutter_w_m2k: float,
) -> float:
    """Clause 8.3.2.2.2 helper for simple-hourly shutter state.

    This is a procedural helper, not a numbered equation.
    """

    return _non_negative(
        "selected_u_w_m2k",
        u_w_plus_shutter_w_m2k if shutter_closed else u_w_w_m2k,
    )


def calculate_transmission_paths_w_k(
    h_d: TransmissionPathTerms | None = None,
    h_g: TransmissionPathTerms | None = None,
    h_u: TransmissionPathTerms | None = None,
    h_a: TransmissionPathTerms | None = None,
) -> dict[str, float]:
    """Calculate H_D, H_g, H_U, H_A and H_tr,adj from Eq. (18) + Eq. (17)."""

    h_d_val = 0.0 if h_d is None else h_d.h_x_w_k()
    h_g_val = 0.0 if h_g is None else h_g.h_x_w_k()
    h_u_val = 0.0 if h_u is None else h_u.h_x_w_k()
    h_a_val = 0.0 if h_a is None else h_a.h_x_w_k()
    return {
        "H_D_w_k": h_d_val,
        "H_g_w_k": h_g_val,
        "H_U_w_k": h_u_val,
        "H_A_w_k": h_a_val,
        "H_tr_adj_w_k": eq_17_overall_transmission_heat_transfer_coefficient_w_k(
            h_d_val, h_g_val, h_u_val, h_a_val
        ),
    }


IMPLEMENTED_CLAUSE_8_EQUATION_IDS = {"EQ_16", "EQ_17", "EQ_18", "EQ_19"}
IMPLEMENTED_CLAUSE_8_TABLE_IDS = {"TBL_4"}


def run_clause_8_self_checks() -> dict[str, object]:
    """Run deterministic equation-consistency checks for Clause 8."""

    q_mj = eq_16_transmission_heat_transfer_mj(100.0, 20.0, 5.0, 2.592)  # 30 days
    q_kwh = eq_16_transmission_heat_transfer_kwh_from_hours(100.0, 20.0, 5.0, 720.0)
    h_x = eq_18_from_numeric_terms_w_k(
        b_tr_x=0.8,
        area_m2=[10.0, 5.0],
        u_w_m2k=[0.2, 1.0],
        length_m=[4.0],
        psi_w_mk=[0.1],
        point_chi_w_k=[0.2],
    )
    h_total = eq_17_overall_transmission_heat_transfer_coefficient_w_k(20.0, 10.0, 5.0, 0.0)
    u_corr = eq_19_reduced_window_u_value_with_shutter_w_m2k(1.5, 1.0, 0.4)
    selected_open = select_hourly_window_u_value_w_m2k(False, 1.5, 1.0)
    selected_closed = select_hourly_window_u_value_w_m2k(True, 1.5, 1.0)
    paths = calculate_transmission_paths_w_k(
        h_d=TransmissionPathTerms(
            b_tr_x=1.0,
            area_terms=(AreaUValueTerm(100.0, 0.2),),
            linear_bridge_terms=(LinearThermalBridgeTerm(10.0, 0.05),),
            point_chi_w_k=(0.5,),
        ),
        h_g=TransmissionPathTerms(b_tr_x=0.7, area_terms=(AreaUValueTerm(50.0, 0.3),)),
    )
    checks = [
        {"check": "table_4_monthly_route", "pass": TABLE_4_THERMAL_TRANSMISSION_PROCEDURE["seasonal_or_monthly"]["total_heat_transfer_by_transmission"] == "8.2"},
        {"check": "table_4_simple_hourly_no_qtr", "pass": TABLE_4_THERMAL_TRANSMISSION_PROCEDURE["simple_hourly"]["total_heat_transfer_by_transmission"] == "not_applicable"},
        {"check": "eq_16_mj", "pass": abs(q_mj - 3888.0) < 1e-9},
        {"check": "eq_16_kwh_wrapper", "pass": abs(q_kwh - 1080.0) < 1e-9},
        {"check": "eq_17_sum", "pass": h_total == 35.0},
        {"check": "eq_18_terms", "pass": abs(h_x - 6.08) < 1e-12},
        {"check": "eq_19_weighted_shutter_u", "pass": abs(u_corr - 1.3) < 1e-12},
        {"check": "simple_hourly_shutter_selection", "pass": selected_open == 1.5 and selected_closed == 1.0},
        {"check": "path_bundle", "pass": abs(paths["H_tr_adj_w_k"] - 31.5) < 1e-12},
    ]
    return {
        "implemented_clause_8_equation_ids": sorted(IMPLEMENTED_CLAUSE_8_EQUATION_IDS),
        "implemented_clause_8_equation_count": len(IMPLEMENTED_CLAUSE_8_EQUATION_IDS),
        "implemented_clause_8_table_ids": sorted(IMPLEMENTED_CLAUSE_8_TABLE_IDS),
        "implemented_clause_8_table_count": len(IMPLEMENTED_CLAUSE_8_TABLE_IDS),
        "checks": checks,
        "all_checks_pass": all(c["pass"] for c in checks),
        "sample_values": {
            "eq_16_q_tr_mj": q_mj,
            "eq_16_q_tr_kwh_wrapper": q_kwh,
            "eq_17_h_total_w_k": h_total,
            "eq_18_h_x_w_k": h_x,
            "eq_19_u_corr_w_m2k": u_corr,
            "path_bundle": paths,
        },
    }
