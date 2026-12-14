"""ISO 13790:2008 Annex B multi-zone calculation with thermal coupling.

Implemented source references
-----------------------------
- Annex B.1: coupled-zone calculations are special cases and require explicit
  reporting of partitioning and input data.
- Annex B.2: simple-hourly coupling rules for one-direction airflow, two-way
  airflow/merged zones and modified RC-network boundary conditions for internal
  partitions.
- Annex B.3, Eq. (B.1)--(B.2): actual mean adjacent-zone temperatures for the
  monthly method.
- Annex B.3: inter-zone transmission and ventilation heat-transfer contributions.
- Annex B.4, Eq. (B.3)--(B.4): inter-zone ventilation heat-transfer coefficients.

The formulas for equivalent simple-hourly boundary temperatures are printed in
Annex B without equation numbers; they are still implemented here because they
are required by Annex B.2.
"""
from __future__ import annotations

from dataclasses import dataclass
from math import isfinite
from typing import Callable, Literal, Mapping, Sequence

AirflowCouplingType = Literal["none", "one_direction", "both_directions_merge_zones"]
Mode = Literal["heating", "cooling"]

AIR_HEAT_CAPACITY_BY_VOLUME_J_M3K = 1200.0


class ISO13790AnnexBValueError(ValueError):
    """Raised when an Annex B coupled-zone input is outside its valid domain."""


def _finite(name: str, value: float) -> float:
    value = float(value)
    if not isfinite(value):
        raise ISO13790AnnexBValueError(f"{name} must be finite, got {value!r}")
    return value


def _non_negative(name: str, value: float) -> float:
    value = _finite(name, value)
    if value < 0.0:
        raise ISO13790AnnexBValueError(f"{name} must be >= 0, got {value!r}")
    return value


def _positive(name: str, value: float) -> float:
    value = _finite(name, value)
    if value <= 0.0:
        raise ISO13790AnnexBValueError(f"{name} must be > 0, got {value!r}")
    return value


@dataclass(frozen=True)
class HeatTransferElementForMeanTemperature:
    """One heat-transfer element k used in Eq. (B.1) and Eq. (B.2).

    h_ht_adj_w_k is the adjusted heat-transfer coefficient used in the monthly
    heat balance. Annex B divides by b_tr to recover the unadjusted coefficient
    for the actual mean-temperature equation.
    """

    h_ht_adj_w_k: float
    b_tr: float
    theta_a_deg_c: float
    duration_megaseconds: float
    name: str = "element"

    def unadjusted_coefficient_times_duration_mj_k(self) -> float:
        h = _non_negative(f"h_ht_adj_w_k[{self.name}]", self.h_ht_adj_w_k)
        b = _positive(f"b_tr[{self.name}]", self.b_tr)
        t = _non_negative(f"duration_megaseconds[{self.name}]", self.duration_megaseconds)
        return h / b * t


@dataclass(frozen=True)
class SimpleHourlyCoupledBoundary:
    theta_es_deg_c: float
    theta_em_deg_c: float
    h_tr_w_augmented_w_k: float
    h_tr_em_augmented_w_k: float


@dataclass(frozen=True)
class InterzoneMonthlyTransfer:
    q_tr_zy_mj: float
    q_ve_z_to_y_mj: float
    theta_difference_k: float


@dataclass(frozen=True)
class IterationResult:
    converged: bool
    iterations: int
    temperatures_by_iteration: list[dict[str, float]]
    max_delta_deg_c: float


def equivalent_boundary_temperature_deg_c(
    theta_external_deg_c: float,
    h_external_w_k: float,
    theta_adjacent_zone_deg_c: float,
    h_internal_partition_w_k: float,
) -> float:
    """Annex B.2 weighted equivalent boundary temperature.

    Used for both the surface-side and mass-side RC-network modifications.
    """
    theta_e = _finite("theta_external_deg_c", theta_external_deg_c)
    h_e = _non_negative("h_external_w_k", h_external_w_k)
    theta_az = _finite("theta_adjacent_zone_deg_c", theta_adjacent_zone_deg_c)
    h_i = _non_negative("h_internal_partition_w_k", h_internal_partition_w_k)
    denominator = h_e + h_i
    if denominator <= 0.0:
        raise ISO13790AnnexBValueError("at least one conductance must be > 0")
    return (theta_e * h_e + theta_az * h_i) / denominator


def simple_hourly_coupled_boundary_conditions(
    *,
    theta_e_deg_c: float,
    theta_az_prev_deg_c: float,
    h_tr_w_w_k: float,
    h_tr_iw_w_k: float,
    h_tr_em_w_k: float,
    h_tr_if_w_k: float,
) -> SimpleHourlyCoupledBoundary:
    """Annex B.2 helper for heat flow through internal partitions.

    The equivalent temperatures are weighted by the conductances connected to
    outdoor and adjacent-zone boundary temperatures. The corresponding network
    conductances are augmented by the internal wall/floor conductances.
    """
    h_w = _non_negative("h_tr_w_w_k", h_tr_w_w_k)
    h_iw = _non_negative("h_tr_iw_w_k", h_tr_iw_w_k)
    h_em = _non_negative("h_tr_em_w_k", h_tr_em_w_k)
    h_if = _non_negative("h_tr_if_w_k", h_tr_if_w_k)
    return SimpleHourlyCoupledBoundary(
        theta_es_deg_c=equivalent_boundary_temperature_deg_c(theta_e_deg_c, h_w, theta_az_prev_deg_c, h_iw),
        theta_em_deg_c=equivalent_boundary_temperature_deg_c(theta_e_deg_c, h_em, theta_az_prev_deg_c, h_if),
        h_tr_w_augmented_w_k=h_w + h_iw,
        h_tr_em_augmented_w_k=h_em + h_if,
    )


def airflow_coupling_instruction(q_z_to_y_m3_s: float, q_y_to_z_m3_s: float) -> AirflowCouplingType:
    """Annex B.2 routing for one-way airflow or two-way merged-zone treatment."""
    q_zy = _non_negative("q_z_to_y_m3_s", q_z_to_y_m3_s)
    q_yz = _non_negative("q_y_to_z_m3_s", q_y_to_z_m3_s)
    if q_zy == 0.0 and q_yz == 0.0:
        return "none"
    if q_zy > 0.0 and q_yz > 0.0:
        return "both_directions_merge_zones"
    return "one_direction"


def interzone_monthly_transmission_mj(
    h_tr_zy_w_k: float,
    theta_z_set_deg_c: float,
    theta_y_mn_deg_c: float,
    duration_megaseconds: float,
) -> float:
    """Annex B.3 monthly inter-zone transmission term.

    Q_tr,zy = H_tr,zy * (theta_z,H/C - theta_y,mn) * t
    """
    return (
        _non_negative("h_tr_zy_w_k", h_tr_zy_w_k)
        * (_finite("theta_z_set_deg_c", theta_z_set_deg_c) - _finite("theta_y_mn_deg_c", theta_y_mn_deg_c))
        * _non_negative("duration_megaseconds", duration_megaseconds)
    )


def interzone_monthly_ventilation_mj(
    h_ve_z_to_y_w_k: float,
    theta_z_set_deg_c: float,
    theta_y_mn_deg_c: float,
    duration_megaseconds: float,
) -> float:
    """Annex B.3 monthly inter-zone ventilation term.

    Q_ve,z->y = H_ve,z->y * (theta_z,H/C - theta_y,mn) * t
    """
    return (
        _non_negative("h_ve_z_to_y_w_k", h_ve_z_to_y_w_k)
        * (_finite("theta_z_set_deg_c", theta_z_set_deg_c) - _finite("theta_y_mn_deg_c", theta_y_mn_deg_c))
        * _non_negative("duration_megaseconds", duration_megaseconds)
    )


def interzone_monthly_transfer(
    *,
    h_tr_zy_w_k: float,
    h_ve_z_to_y_w_k: float,
    theta_z_set_deg_c: float,
    theta_y_mn_deg_c: float,
    duration_megaseconds: float,
) -> InterzoneMonthlyTransfer:
    """Return both Annex B.3 inter-zone heat-transfer contributions."""
    dt = _finite("theta_z_set_deg_c", theta_z_set_deg_c) - _finite("theta_y_mn_deg_c", theta_y_mn_deg_c)
    return InterzoneMonthlyTransfer(
        q_tr_zy_mj=interzone_monthly_transmission_mj(h_tr_zy_w_k, theta_z_set_deg_c, theta_y_mn_deg_c, duration_megaseconds),
        q_ve_z_to_y_mj=interzone_monthly_ventilation_mj(h_ve_z_to_y_w_k, theta_z_set_deg_c, theta_y_mn_deg_c, duration_megaseconds),
        theta_difference_k=dt,
    )


def eq_b_1_actual_mean_temperature_heating_deg_c(
    *,
    q_h_gn_mj: float,
    q_h_nd_mj: float,
    elements: Sequence[HeatTransferElementForMeanTemperature],
) -> float:
    """ISO 13790:2008 Annex B Eq. (B.1), heating mode.

    The equation expresses the adjacent zone's actual mean temperature from the
    monthly heat balance, including overheating in heating mode.
    """
    if not elements:
        raise ISO13790AnnexBValueError("at least one heat-transfer element is required")
    numerator = _finite("q_h_gn_mj", q_h_gn_mj) + _non_negative("q_h_nd_mj", q_h_nd_mj)
    denominator = 0.0
    for element in elements:
        hdt = element.unadjusted_coefficient_times_duration_mj_k()
        numerator += hdt * _finite(f"theta_a_deg_c[{element.name}]", element.theta_a_deg_c)
        denominator += hdt
    if denominator <= 0.0:
        raise ISO13790AnnexBValueError("sum of heat-transfer terms must be > 0")
    return numerator / denominator


def eq_b_2_actual_mean_temperature_cooling_deg_c(
    *,
    q_c_gn_mj: float,
    q_c_nd_mj: float,
    elements: Sequence[HeatTransferElementForMeanTemperature],
) -> float:
    """ISO 13790:2008 Annex B Eq. (B.2), cooling mode.

    The equation expresses the adjacent zone's actual mean temperature from the
    monthly heat balance, including undercooling in cooling mode.
    """
    if not elements:
        raise ISO13790AnnexBValueError("at least one heat-transfer element is required")
    numerator = _finite("q_c_gn_mj", q_c_gn_mj) - _non_negative("q_c_nd_mj", q_c_nd_mj)
    denominator = 0.0
    for element in elements:
        hdt = element.unadjusted_coefficient_times_duration_mj_k()
        numerator += hdt * _finite(f"theta_a_deg_c[{element.name}]", element.theta_a_deg_c)
        denominator += hdt
    if denominator <= 0.0:
        raise ISO13790AnnexBValueError("sum of heat-transfer terms must be > 0")
    return numerator / denominator


def eq_b_3_h_ve_z_to_y_w_k(
    q_v_z_to_y_m3_s: float,
    *,
    air_heat_capacity_by_volume_j_m3k: float = AIR_HEAT_CAPACITY_BY_VOLUME_J_M3K,
) -> float:
    """ISO 13790:2008 Annex B Eq. (B.3).

    H_ve,z->y = rho_a * c_a * q_v,z->y.
    """
    return _non_negative("air_heat_capacity_by_volume_j_m3k", air_heat_capacity_by_volume_j_m3k) * _non_negative("q_v_z_to_y_m3_s", q_v_z_to_y_m3_s)


def eq_b_4_h_ve_y_to_z_w_k(
    q_v_y_to_z_m3_s: float,
    *,
    air_heat_capacity_by_volume_j_m3k: float = AIR_HEAT_CAPACITY_BY_VOLUME_J_M3K,
) -> float:
    """ISO 13790:2008 Annex B Eq. (B.4).

    H_ve,y->z = rho_a * c_a * q_v,y->z.
    """
    return _non_negative("air_heat_capacity_by_volume_j_m3k", air_heat_capacity_by_volume_j_m3k) * _non_negative("q_v_y_to_z_m3_s", q_v_y_to_z_m3_s)


def iterate_monthly_coupled_zone_temperatures(
    initial_temperatures_deg_c: Mapping[str, float],
    update_function: Callable[[Mapping[str, float]], Mapping[str, float]],
    *,
    tolerance_deg_c: float = 0.3,
    max_iterations: int = 20,
) -> IterationResult:
    """Annex B.3 generic iteration controller for coupled monthly zones.

    The standard defines the iteration sequence, while the actual zone energy
    need calculation depends on the caller's already-implemented Clause 7--13
    workflow. This helper enforces the Annex B stopping criterion.
    """
    if not initial_temperatures_deg_c:
        raise ISO13790AnnexBValueError("initial_temperatures_deg_c must not be empty")
    current = {name: _finite(f"initial_temperature[{name}]", value) for name, value in initial_temperatures_deg_c.items()}
    history = [dict(current)]
    tol = _non_negative("tolerance_deg_c", tolerance_deg_c)
    max_iter = int(max_iterations)
    if max_iter <= 0:
        raise ISO13790AnnexBValueError("max_iterations must be > 0")
    last_delta = float("inf")
    for iteration in range(1, max_iter + 1):
        new_values = {name: _finite(f"updated_temperature[{name}]", value) for name, value in update_function(current).items()}
        if set(new_values) != set(current):
            raise ISO13790AnnexBValueError("update_function must return the same zone keys")
        last_delta = max(abs(new_values[name] - current[name]) for name in current)
        history.append(dict(new_values))
        current = new_values
        if last_delta <= tol:
            return IterationResult(True, iteration, history, last_delta)
    return IterationResult(False, max_iter, history, last_delta)


IMPLEMENTED_ANNEX_B_EQUATION_IDS = {"EQ_B_1", "EQ_B_2", "EQ_B_3", "EQ_B_4"}
IMPLEMENTED_ANNEX_B_TABLE_IDS: set[str] = set()


def run_annex_b_self_checks() -> dict:
    boundary = simple_hourly_coupled_boundary_conditions(
        theta_e_deg_c=0.0,
        theta_az_prev_deg_c=20.0,
        h_tr_w_w_k=10.0,
        h_tr_iw_w_k=5.0,
        h_tr_em_w_k=30.0,
        h_tr_if_w_k=10.0,
    )
    elements = (HeatTransferElementForMeanTemperature(100.0, 1.0, 0.0, 2.592, "external"),)
    theta_h = eq_b_1_actual_mean_temperature_heating_deg_c(q_h_gn_mj=500.0, q_h_nd_mj=1000.0, elements=elements)
    theta_c = eq_b_2_actual_mean_temperature_cooling_deg_c(q_c_gn_mj=500.0, q_c_nd_mj=100.0, elements=elements)
    transfer = interzone_monthly_transfer(
        h_tr_zy_w_k=20.0,
        h_ve_z_to_y_w_k=12.0,
        theta_z_set_deg_c=20.0,
        theta_y_mn_deg_c=18.0,
        duration_megaseconds=2.592,
    )
    h_zy = eq_b_3_h_ve_z_to_y_w_k(0.05)
    h_yz = eq_b_4_h_ve_y_to_z_w_k(0.02)

    def updater(values: Mapping[str, float]) -> Mapping[str, float]:
        return {"Z1": 20.0 + 0.2 * (values["Z2"] - 18.0), "Z2": 18.0 + 0.2 * (values["Z1"] - 20.0)}

    iteration = iterate_monthly_coupled_zone_temperatures({"Z1": 20.0, "Z2": 18.0}, updater, tolerance_deg_c=0.3)
    checks = [
        {"check": "annex_b2_equivalent_surface_temperature", "pass": abs(boundary.theta_es_deg_c - (100.0 / 15.0)) < 1e-12},
        {"check": "annex_b2_equivalent_mass_temperature", "pass": abs(boundary.theta_em_deg_c - 5.0) < 1e-12},
        {"check": "annex_b2_augmented_conductances", "pass": boundary.h_tr_w_augmented_w_k == 15.0 and boundary.h_tr_em_augmented_w_k == 40.0},
        {"check": "annex_b_airflow_instruction_one_way", "pass": airflow_coupling_instruction(0.05, 0.0) == "one_direction"},
        {"check": "annex_b_airflow_instruction_merge", "pass": airflow_coupling_instruction(0.05, 0.02) == "both_directions_merge_zones"},
        {"check": "eq_b1_heating_actual_mean_temperature", "pass": abs(theta_h - (1500.0 / 259.2)) < 1e-12},
        {"check": "eq_b2_cooling_actual_mean_temperature", "pass": abs(theta_c - (400.0 / 259.2)) < 1e-12},
        {"check": "interzone_monthly_transfer", "pass": transfer.q_tr_zy_mj == 103.68 and transfer.q_ve_z_to_y_mj == 62.208},
        {"check": "eq_b3_b4_ventilation_coefficients", "pass": h_zy == 60.0 and h_yz == 24.0},
        {"check": "annex_b_monthly_iteration_controller", "pass": iteration.converged and iteration.iterations == 1},
    ]
    return {
        "implemented_annex_b_equation_ids": sorted(IMPLEMENTED_ANNEX_B_EQUATION_IDS),
        "implemented_annex_b_equation_count": len(IMPLEMENTED_ANNEX_B_EQUATION_IDS),
        "implemented_annex_b_table_ids": sorted(IMPLEMENTED_ANNEX_B_TABLE_IDS),
        "implemented_annex_b_table_count": len(IMPLEMENTED_ANNEX_B_TABLE_IDS),
        "checks": checks,
        "all_checks_pass": all(c["pass"] for c in checks),
        "sample_values": {
            "simple_hourly_boundary": boundary.__dict__,
            "theta_heating_mean_deg_c": theta_h,
            "theta_cooling_mean_deg_c": theta_c,
            "interzone_transfer": transfer.__dict__,
            "h_ve_z_to_y_w_k": h_zy,
            "h_ve_y_to_z_w_k": h_yz,
            "iteration": iteration.__dict__,
        },
    }
