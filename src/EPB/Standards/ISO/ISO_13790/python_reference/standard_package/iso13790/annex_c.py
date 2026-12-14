"""ISO 13790:2008 Annex C simple hourly 5R1C method.

This module implements the full equation set C.1--C.13 and the related
Clause 12 helpers needed by Annex C.  The implementation is deliberately
explicit rather than compact: every source equation has a small named function
so that the audit register can map each formula to code and tests.

Scope
-----
Implemented:
- Annex C.2 heat-flow split, Eq. C.1--C.3
- Annex C.3 node temperatures for a prescribed heating/cooling load,
  Eq. C.4--C.12
- Annex C.4 actual heating/cooling load procedure with available-power limits,
  Eq. C.13
- Clause 12.2.2 / 12.3.1 support equations used by Annex C:
  Eq. 63--66

Not implemented here:
- upstream derivation of H_tr,w, H_tr,op, H_ve, theta_sup, internal gains,
  solar gains, and climate series from Clauses 8--11 / Annex F.
- EN 15265 hourly climate data required for Annex J's published simple-hourly
  worked example.
"""
from __future__ import annotations

from dataclasses import dataclass, asdict
from math import isfinite
from typing import Literal, Sequence


TemperatureControlNode = Literal["air", "operative"]


def _finite(name: str, value: float) -> float:
    value = float(value)
    if not isfinite(value):
        raise ValueError(f"{name} must be finite, got {value!r}")
    return value


def _positive(name: str, value: float) -> float:
    value = _finite(name, value)
    if value <= 0.0:
        raise ValueError(f"{name} must be > 0, got {value!r}")
    return value


def _non_negative(name: str, value: float) -> float:
    value = _finite(name, value)
    if value < 0.0:
        raise ValueError(f"{name} must be >= 0, got {value!r}")
    return value


def _harmonic_conductance(name: str, *conductances_w_k: float) -> float:
    """Series-combine conductances by reciprocal summation."""
    if not conductances_w_k:
        raise ValueError("at least one conductance is required")
    inv_sum = 0.0
    for i, h in enumerate(conductances_w_k):
        h = _positive(f"{name}[{i}]", h)
        inv_sum += 1.0 / h
    return 1.0 / inv_sum


@dataclass(frozen=True)
class AnnexCNetwork:
    """Fixed 5R1C network parameters for a thermal zone.

    Units follow ISO 13790 Annex C:
    - conductances: W/K
    - areas: m2
    - heat capacity: J/K
    """

    area_floor_m2: float
    area_total_internal_m2: float
    area_mass_m2: float
    heat_capacity_m_j_k: float
    h_tr_w_w_k: float
    h_tr_op_w_k: float
    h_ve_w_k: float
    h_tr_is_w_k: float
    h_tr_ms_w_k: float
    h_tr_em_w_k: float

    def __post_init__(self) -> None:
        for name, value in asdict(self).items():
            if name == "h_ve_w_k":
                _non_negative(name, value)
            else:
                _positive(name, value)

    @classmethod
    def from_basic_inputs(
        cls,
        *,
        area_floor_m2: float,
        area_total_internal_m2: float,
        area_mass_m2: float,
        heat_capacity_m_j_k: float,
        h_tr_w_w_k: float,
        h_tr_op_w_k: float,
        h_ve_w_k: float,
        h_is_w_m2k: float = 3.45,
        h_ms_w_m2k: float = 9.1,
    ) -> "AnnexCNetwork":
        """Build a network from the basic quantities used around 7.2.2 and 12.2.2."""
        h_tr_is = eq_9_h_tr_is(h_is_w_m2k, area_total_internal_m2)
        h_tr_ms = eq_64_h_tr_ms(h_ms_w_m2k, area_mass_m2)
        h_tr_em = eq_63_h_tr_em(h_tr_op_w_k, h_tr_ms)
        return cls(
            area_floor_m2=area_floor_m2,
            area_total_internal_m2=area_total_internal_m2,
            area_mass_m2=area_mass_m2,
            heat_capacity_m_j_k=heat_capacity_m_j_k,
            h_tr_w_w_k=h_tr_w_w_k,
            h_tr_op_w_k=h_tr_op_w_k,
            h_ve_w_k=h_ve_w_k,
            h_tr_is_w_k=h_tr_is,
            h_tr_ms_w_k=h_tr_ms,
            h_tr_em_w_k=h_tr_em,
        )


@dataclass(frozen=True)
class AnnexCHourInput:
    """Single-hour input for the Annex C calculation."""

    theta_e_deg_c: float
    theta_sup_deg_c: float
    phi_int_w: float
    phi_sol_w: float
    theta_air_h_set_deg_c: float
    theta_air_c_set_deg_c: float
    phi_h_max_w: float = float("inf")
    phi_c_max_w: float = float("-inf")

    def __post_init__(self) -> None:
        _finite("theta_e_deg_c", self.theta_e_deg_c)
        _finite("theta_sup_deg_c", self.theta_sup_deg_c)
        _finite("phi_int_w", self.phi_int_w)
        _finite("phi_sol_w", self.phi_sol_w)
        _finite("theta_air_h_set_deg_c", self.theta_air_h_set_deg_c)
        _finite("theta_air_c_set_deg_c", self.theta_air_c_set_deg_c)
        _finite("phi_h_max_w", self.phi_h_max_w)
        _finite("phi_c_max_w", self.phi_c_max_w)
        if self.theta_air_h_set_deg_c > self.theta_air_c_set_deg_c:
            raise ValueError("heating set-point must be <= cooling set-point")
        if self.phi_h_max_w < 0:
            raise ValueError("maximum heating power must be >= 0")
        if self.phi_c_max_w > 0:
            raise ValueError("maximum cooling power must be <= 0")


@dataclass(frozen=True)
class AnnexCNodeTemperatures:
    """Node temperatures and intermediate quantities for one time step."""

    theta_m_t_deg_c: float
    theta_m_avg_deg_c: float
    theta_s_deg_c: float
    theta_air_deg_c: float
    theta_op_deg_c: float
    phi_ia_w: float
    phi_m_w: float
    phi_st_w: float
    phi_mtot_w: float
    h_tr_1_w_k: float
    h_tr_2_w_k: float
    h_tr_3_w_k: float
    phi_hc_nd_w: float


@dataclass(frozen=True)
class AnnexCHourResult:
    """Result of C.4 actual heating/cooling load procedure for one hour."""

    phi_hc_nd_ac_w: float
    q_hc_nd_mj: float
    theta_air_ac_deg_c: float
    theta_op_ac_deg_c: float
    theta_s_deg_c: float
    theta_m_t_deg_c: float
    theta_m_avg_deg_c: float
    mode: Literal["free_floating", "heating", "cooling"]
    limited_by_available_power: bool
    unrestricted_phi_hc_nd_w: float
    free_floating_theta_air_deg_c: float
    free_floating_theta_op_deg_c: float


# ---------------------------------------------------------------------------
# Clause 12 helpers used by Annex C
# ---------------------------------------------------------------------------


def eq_63_h_tr_em(h_tr_op_w_k: float, h_tr_ms_w_k: float) -> float:
    """ISO 13790:2008 Eq. (63), Clause 12.2.2.

    Split the opaque transmission conductance into the mass-external branch.
    """
    h_tr_op = _positive("h_tr_op_w_k", h_tr_op_w_k)
    h_tr_ms = _positive("h_tr_ms_w_k", h_tr_ms_w_k)
    denominator = 1.0 / h_tr_op - 1.0 / h_tr_ms
    if denominator <= 0.0:
        raise ValueError(
            "invalid split: Eq. (63) requires 1/H_tr,op - 1/H_tr,ms > 0; "
            f"got H_tr,op={h_tr_op}, H_tr,ms={h_tr_ms}"
        )
    return 1.0 / denominator


def eq_64_h_tr_ms(h_ms_w_m2k: float, area_mass_m2: float) -> float:
    """ISO 13790:2008 Eq. (64), Clause 12.2.2."""
    return _positive("h_ms_w_m2k", h_ms_w_m2k) * _positive("area_mass_m2", area_mass_m2)


def eq_65_effective_mass_area_m2(heat_capacity_m_j_k: float, kappa_j_j_m2k: Sequence[float], area_j_m2: Sequence[float]) -> float:
    """ISO 13790:2008 Eq. (65), Clause 12.2.2.

    A_m = C_m^2 / sum(kappa_j^2 * A_j)
    """
    cm = _positive("heat_capacity_m_j_k", heat_capacity_m_j_k)
    if len(kappa_j_j_m2k) != len(area_j_m2) or not kappa_j_j_m2k:
        raise ValueError("kappa_j_j_m2k and area_j_m2 must have equal non-zero length")
    denominator = 0.0
    for i, (kappa, area) in enumerate(zip(kappa_j_j_m2k, area_j_m2)):
        kappa = _positive(f"kappa_j_j_m2k[{i}]", kappa)
        area = _positive(f"area_j_m2[{i}]", area)
        denominator += (kappa * kappa) * area
    return (cm * cm) / denominator


def eq_66_internal_heat_capacity_j_k(kappa_j_j_m2k: Sequence[float], area_j_m2: Sequence[float]) -> float:
    """ISO 13790:2008 Eq. (66), Clause 12.3.1.1."""
    if len(kappa_j_j_m2k) != len(area_j_m2) or not kappa_j_j_m2k:
        raise ValueError("kappa_j_j_m2k and area_j_m2 must have equal non-zero length")
    total = 0.0
    for i, (kappa, area) in enumerate(zip(kappa_j_j_m2k, area_j_m2)):
        total += _positive(f"kappa_j_j_m2k[{i}]", kappa) * _positive(f"area_j_m2[{i}]", area)
    return total


def eq_9_h_tr_is(h_is_w_m2k: float, area_total_internal_m2: float) -> float:
    """ISO 13790:2008 Eq. (9), Clause 7.2.2.2."""
    return _positive("h_is_w_m2k", h_is_w_m2k) * _positive("area_total_internal_m2", area_total_internal_m2)


# ---------------------------------------------------------------------------
# Annex C.2 heat-flow split
# ---------------------------------------------------------------------------


def eq_c1_phi_ia(phi_int_w: float) -> float:
    """ISO 13790:2008 Eq. (C.1): heat flow to air node."""
    return 0.5 * _finite("phi_int_w", phi_int_w)


def eq_c2_phi_m(phi_int_w: float, phi_sol_w: float, area_mass_m2: float, area_total_internal_m2: float) -> float:
    """ISO 13790:2008 Eq. (C.2): heat flow to mass node."""
    phi_int = _finite("phi_int_w", phi_int_w)
    phi_sol = _finite("phi_sol_w", phi_sol_w)
    area_mass = _positive("area_mass_m2", area_mass_m2)
    area_total = _positive("area_total_internal_m2", area_total_internal_m2)
    return (area_mass / area_total) * (0.5 * phi_int + phi_sol)


def eq_c3_phi_st(
    phi_int_w: float,
    phi_sol_w: float,
    area_mass_m2: float,
    area_total_internal_m2: float,
    h_tr_w_w_k: float,
    h_ms_w_m2k: float = 9.1,
) -> float:
    """ISO 13790:2008 Eq. (C.3): heat flow to surface/central node."""
    phi_int = _finite("phi_int_w", phi_int_w)
    phi_sol = _finite("phi_sol_w", phi_sol_w)
    area_mass = _positive("area_mass_m2", area_mass_m2)
    area_total = _positive("area_total_internal_m2", area_total_internal_m2)
    h_tr_w = _non_negative("h_tr_w_w_k", h_tr_w_w_k)
    h_ms = _positive("h_ms_w_m2k", h_ms_w_m2k)
    factor = 1.0 - (area_mass / area_total) - (h_tr_w / (h_ms * area_total))
    return factor * (0.5 * phi_int + phi_sol)


def annex_c_heat_flow_split(
    phi_int_w: float,
    phi_sol_w: float,
    network: AnnexCNetwork,
) -> tuple[float, float, float]:
    """Return (Phi_ia, Phi_m, Phi_st) from Eq. C.1--C.3."""
    return (
        eq_c1_phi_ia(phi_int_w),
        eq_c2_phi_m(phi_int_w, phi_sol_w, network.area_mass_m2, network.area_total_internal_m2),
        eq_c3_phi_st(phi_int_w, phi_sol_w, network.area_mass_m2, network.area_total_internal_m2, network.h_tr_w_w_k),
    )


# ---------------------------------------------------------------------------
# Annex C.3 temperature solution for prescribed heating/cooling power
# ---------------------------------------------------------------------------


def eq_c6_h_tr_1(h_ve_w_k: float, h_tr_is_w_k: float) -> float:
    """ISO 13790:2008 Eq. (C.6).

    The limiting value for zero ventilation is 0 W/K. This is needed for
    EN 15265 / Annex J schedules with no night/weekend ventilation.
    """
    h_ve = _non_negative("h_ve_w_k", h_ve_w_k)
    h_is = _positive("h_tr_is_w_k", h_tr_is_w_k)
    if h_ve == 0.0:
        return 0.0
    return _harmonic_conductance("H_tr,1", h_ve, h_is)


def eq_c7_h_tr_2(h_tr_1_w_k: float, h_tr_w_w_k: float) -> float:
    """ISO 13790:2008 Eq. (C.7).

    H_tr,1 may be zero for scheduled hours with zero ventilation.
    """
    return _non_negative("h_tr_1_w_k", h_tr_1_w_k) + _non_negative("h_tr_w_w_k", h_tr_w_w_k)


def eq_c8_h_tr_3(h_tr_2_w_k: float, h_tr_ms_w_k: float) -> float:
    """ISO 13790:2008 Eq. (C.8)."""
    return _harmonic_conductance("H_tr,3", h_tr_2_w_k, h_tr_ms_w_k)


def eq_c5_phi_mtot(
    *,
    phi_m_w: float,
    phi_st_w: float,
    phi_ia_w: float,
    phi_hc_nd_w: float,
    theta_e_deg_c: float,
    theta_sup_deg_c: float,
    h_tr_em_w_k: float,
    h_tr_w_w_k: float,
    h_ve_w_k: float,
    h_tr_1_w_k: float,
    h_tr_2_w_k: float,
    h_tr_3_w_k: float,
) -> float:
    """ISO 13790:2008 Eq. (C.5)."""
    phi_m = _finite("phi_m_w", phi_m_w)
    phi_st = _finite("phi_st_w", phi_st_w)
    phi_ia = _finite("phi_ia_w", phi_ia_w)
    phi_hc = _finite("phi_hc_nd_w", phi_hc_nd_w)
    theta_e = _finite("theta_e_deg_c", theta_e_deg_c)
    theta_sup = _finite("theta_sup_deg_c", theta_sup_deg_c)
    h_tr_em = _positive("h_tr_em_w_k", h_tr_em_w_k)
    h_tr_w = _non_negative("h_tr_w_w_k", h_tr_w_w_k)
    h_ve = _non_negative("h_ve_w_k", h_ve_w_k)
    h_tr_1 = _non_negative("h_tr_1_w_k", h_tr_1_w_k)
    h_tr_2 = _positive("h_tr_2_w_k", h_tr_2_w_k)
    h_tr_3 = _positive("h_tr_3_w_k", h_tr_3_w_k)

    if h_ve == 0.0:
        ventilation_coupled_term = phi_ia + phi_hc
    else:
        ventilation_coupled_term = h_tr_1 * (((phi_ia + phi_hc) / h_ve) + theta_sup)
    bracket = phi_st + h_tr_w * theta_e + ventilation_coupled_term
    return phi_m + h_tr_em * theta_e + h_tr_3 * bracket / h_tr_2


def eq_c4_theta_m_t(
    *,
    theta_m_t_prev_deg_c: float,
    heat_capacity_m_j_k: float,
    h_tr_3_w_k: float,
    h_tr_em_w_k: float,
    phi_mtot_w: float,
) -> float:
    """ISO 13790:2008 Eq. (C.4)."""
    theta_prev = _finite("theta_m_t_prev_deg_c", theta_m_t_prev_deg_c)
    cm = _positive("heat_capacity_m_j_k", heat_capacity_m_j_k)
    h_tr_3 = _positive("h_tr_3_w_k", h_tr_3_w_k)
    h_tr_em = _positive("h_tr_em_w_k", h_tr_em_w_k)
    phi_mtot = _finite("phi_mtot_w", phi_mtot_w)
    c_over_dt = cm / 3600.0
    h_sum = h_tr_3 + h_tr_em
    numerator = theta_prev * (c_over_dt - 0.5 * h_sum) + phi_mtot
    denominator = c_over_dt + 0.5 * h_sum
    return numerator / denominator


def eq_c9_theta_m_avg(theta_m_t_deg_c: float, theta_m_t_prev_deg_c: float) -> float:
    """ISO 13790:2008 Eq. (C.9)."""
    return 0.5 * (_finite("theta_m_t_deg_c", theta_m_t_deg_c) + _finite("theta_m_t_prev_deg_c", theta_m_t_prev_deg_c))


def eq_c10_theta_s(
    *,
    theta_m_avg_deg_c: float,
    phi_st_w: float,
    phi_ia_w: float,
    phi_hc_nd_w: float,
    theta_e_deg_c: float,
    theta_sup_deg_c: float,
    h_tr_ms_w_k: float,
    h_tr_w_w_k: float,
    h_ve_w_k: float,
    h_tr_1_w_k: float,
) -> float:
    """ISO 13790:2008 Eq. (C.10)."""
    theta_m = _finite("theta_m_avg_deg_c", theta_m_avg_deg_c)
    phi_st = _finite("phi_st_w", phi_st_w)
    phi_ia = _finite("phi_ia_w", phi_ia_w)
    phi_hc = _finite("phi_hc_nd_w", phi_hc_nd_w)
    theta_e = _finite("theta_e_deg_c", theta_e_deg_c)
    theta_sup = _finite("theta_sup_deg_c", theta_sup_deg_c)
    h_tr_ms = _positive("h_tr_ms_w_k", h_tr_ms_w_k)
    h_tr_w = _non_negative("h_tr_w_w_k", h_tr_w_w_k)
    h_ve = _non_negative("h_ve_w_k", h_ve_w_k)
    h_tr_1 = _non_negative("h_tr_1_w_k", h_tr_1_w_k)
    if h_ve == 0.0:
        ventilation_coupled_term = phi_ia + phi_hc
    else:
        ventilation_coupled_term = h_tr_1 * (theta_sup + (phi_ia + phi_hc) / h_ve)
    numerator = (
        h_tr_ms * theta_m
        + phi_st
        + h_tr_w * theta_e
        + ventilation_coupled_term
    )
    denominator = h_tr_ms + h_tr_w + h_tr_1
    return numerator / denominator


def eq_c11_theta_air(
    *,
    theta_s_deg_c: float,
    theta_sup_deg_c: float,
    phi_ia_w: float,
    phi_hc_nd_w: float,
    h_tr_is_w_k: float,
    h_ve_w_k: float,
) -> float:
    """ISO 13790:2008 Eq. (C.11)."""
    theta_s = _finite("theta_s_deg_c", theta_s_deg_c)
    theta_sup = _finite("theta_sup_deg_c", theta_sup_deg_c)
    phi_ia = _finite("phi_ia_w", phi_ia_w)
    phi_hc = _finite("phi_hc_nd_w", phi_hc_nd_w)
    h_tr_is = _positive("h_tr_is_w_k", h_tr_is_w_k)
    h_ve = _non_negative("h_ve_w_k", h_ve_w_k)
    return (h_tr_is * theta_s + h_ve * theta_sup + phi_ia + phi_hc) / (h_tr_is + h_ve)


def eq_c12_theta_op(theta_air_deg_c: float, theta_s_deg_c: float) -> float:
    """ISO 13790:2008 Eq. (C.12)."""
    return 0.3 * _finite("theta_air_deg_c", theta_air_deg_c) + 0.7 * _finite("theta_s_deg_c", theta_s_deg_c)


def calculate_temperatures_for_power(
    *,
    network: AnnexCNetwork,
    hour: AnnexCHourInput,
    theta_m_t_prev_deg_c: float,
    phi_hc_nd_w: float,
) -> AnnexCNodeTemperatures:
    """Apply Eq. C.1--C.12 for a prescribed heating/cooling power."""
    phi_hc = _finite("phi_hc_nd_w", phi_hc_nd_w)
    phi_ia = eq_c1_phi_ia(hour.phi_int_w)
    phi_m = eq_c2_phi_m(hour.phi_int_w, hour.phi_sol_w, network.area_mass_m2, network.area_total_internal_m2)
    phi_st = eq_c3_phi_st(hour.phi_int_w, hour.phi_sol_w, network.area_mass_m2, network.area_total_internal_m2, network.h_tr_w_w_k)

    h_tr_1 = eq_c6_h_tr_1(network.h_ve_w_k, network.h_tr_is_w_k)
    h_tr_2 = eq_c7_h_tr_2(h_tr_1, network.h_tr_w_w_k)
    h_tr_3 = eq_c8_h_tr_3(h_tr_2, network.h_tr_ms_w_k)
    phi_mtot = eq_c5_phi_mtot(
        phi_m_w=phi_m,
        phi_st_w=phi_st,
        phi_ia_w=phi_ia,
        phi_hc_nd_w=phi_hc,
        theta_e_deg_c=hour.theta_e_deg_c,
        theta_sup_deg_c=hour.theta_sup_deg_c,
        h_tr_em_w_k=network.h_tr_em_w_k,
        h_tr_w_w_k=network.h_tr_w_w_k,
        h_ve_w_k=network.h_ve_w_k,
        h_tr_1_w_k=h_tr_1,
        h_tr_2_w_k=h_tr_2,
        h_tr_3_w_k=h_tr_3,
    )
    theta_m_t = eq_c4_theta_m_t(
        theta_m_t_prev_deg_c=theta_m_t_prev_deg_c,
        heat_capacity_m_j_k=network.heat_capacity_m_j_k,
        h_tr_3_w_k=h_tr_3,
        h_tr_em_w_k=network.h_tr_em_w_k,
        phi_mtot_w=phi_mtot,
    )
    theta_m_avg = eq_c9_theta_m_avg(theta_m_t, theta_m_t_prev_deg_c)
    theta_s = eq_c10_theta_s(
        theta_m_avg_deg_c=theta_m_avg,
        phi_st_w=phi_st,
        phi_ia_w=phi_ia,
        phi_hc_nd_w=phi_hc,
        theta_e_deg_c=hour.theta_e_deg_c,
        theta_sup_deg_c=hour.theta_sup_deg_c,
        h_tr_ms_w_k=network.h_tr_ms_w_k,
        h_tr_w_w_k=network.h_tr_w_w_k,
        h_ve_w_k=network.h_ve_w_k,
        h_tr_1_w_k=h_tr_1,
    )
    theta_air = eq_c11_theta_air(
        theta_s_deg_c=theta_s,
        theta_sup_deg_c=hour.theta_sup_deg_c,
        phi_ia_w=phi_ia,
        phi_hc_nd_w=phi_hc,
        h_tr_is_w_k=network.h_tr_is_w_k,
        h_ve_w_k=network.h_ve_w_k,
    )
    theta_op = eq_c12_theta_op(theta_air, theta_s)
    return AnnexCNodeTemperatures(
        theta_m_t_deg_c=theta_m_t,
        theta_m_avg_deg_c=theta_m_avg,
        theta_s_deg_c=theta_s,
        theta_air_deg_c=theta_air,
        theta_op_deg_c=theta_op,
        phi_ia_w=phi_ia,
        phi_m_w=phi_m,
        phi_st_w=phi_st,
        phi_mtot_w=phi_mtot,
        h_tr_1_w_k=h_tr_1,
        h_tr_2_w_k=h_tr_2,
        h_tr_3_w_k=h_tr_3,
        phi_hc_nd_w=phi_hc,
    )


# ---------------------------------------------------------------------------
# Annex C.4 actual load procedure
# ---------------------------------------------------------------------------


def eq_c13_phi_hc_unrestricted(
    *,
    phi_hc_nd_10_w: float,
    theta_set_deg_c: float,
    theta_0_deg_c: float,
    theta_10_deg_c: float,
) -> float:
    """ISO 13790:2008 Eq. (C.13)."""
    phi10 = _finite("phi_hc_nd_10_w", phi_hc_nd_10_w)
    theta_set = _finite("theta_set_deg_c", theta_set_deg_c)
    theta0 = _finite("theta_0_deg_c", theta_0_deg_c)
    theta10 = _finite("theta_10_deg_c", theta_10_deg_c)
    denominator = theta10 - theta0
    if abs(denominator) < 1e-12:
        raise ValueError("theta_10 and theta_0 are too close; cannot apply Eq. (C.13)")
    return phi10 * (theta_set - theta0) / denominator


def calculate_actual_load_one_hour(
    *,
    network: AnnexCNetwork,
    hour: AnnexCHourInput,
    theta_m_t_prev_deg_c: float,
    control_node: TemperatureControlNode = "air",
) -> AnnexCHourResult:
    """Apply Annex C.4 for one hour.

    The standard procedure is based on air temperature.  ``control_node='operative'``
    provides the adaptation anticipated by C.4.2, using the same linear response
    procedure but applied to Eq. C.12 operative temperature.
    """
    if control_node not in ("air", "operative"):
        raise ValueError("control_node must be 'air' or 'operative'")

    free = calculate_temperatures_for_power(
        network=network,
        hour=hour,
        theta_m_t_prev_deg_c=theta_m_t_prev_deg_c,
        phi_hc_nd_w=0.0,
    )
    theta0 = free.theta_air_deg_c if control_node == "air" else free.theta_op_deg_c

    # Step 1: free-floating temperature lies between heating and cooling set-points.
    if hour.theta_air_h_set_deg_c <= theta0 <= hour.theta_air_c_set_deg_c:
        return AnnexCHourResult(
            phi_hc_nd_ac_w=0.0,
            q_hc_nd_mj=0.0,
            theta_air_ac_deg_c=free.theta_air_deg_c,
            theta_op_ac_deg_c=free.theta_op_deg_c,
            theta_s_deg_c=free.theta_s_deg_c,
            theta_m_t_deg_c=free.theta_m_t_deg_c,
            theta_m_avg_deg_c=free.theta_m_avg_deg_c,
            mode="free_floating",
            limited_by_available_power=False,
            unrestricted_phi_hc_nd_w=0.0,
            free_floating_theta_air_deg_c=free.theta_air_deg_c,
            free_floating_theta_op_deg_c=free.theta_op_deg_c,
        )

    # Step 2: choose set-point and calculate the unrestricted load by Eq. C.13.
    if theta0 > hour.theta_air_c_set_deg_c:
        theta_set = hour.theta_air_c_set_deg_c
        mode: Literal["heating", "cooling"] = "cooling"
    else:
        theta_set = hour.theta_air_h_set_deg_c
        mode = "heating"

    phi_hc_nd_10 = 10.0 * network.area_floor_m2
    plus_10 = calculate_temperatures_for_power(
        network=network,
        hour=hour,
        theta_m_t_prev_deg_c=theta_m_t_prev_deg_c,
        phi_hc_nd_w=phi_hc_nd_10,
    )
    theta10 = plus_10.theta_air_deg_c if control_node == "air" else plus_10.theta_op_deg_c
    phi_un = eq_c13_phi_hc_unrestricted(
        phi_hc_nd_10_w=phi_hc_nd_10,
        theta_set_deg_c=theta_set,
        theta_0_deg_c=theta0,
        theta_10_deg_c=theta10,
    )

    # Step 3: check available power. Heating is positive, cooling is negative.
    if hour.phi_c_max_w <= phi_un <= hour.phi_h_max_w:
        final_phi = phi_un
        limited = False
    else:
        final_phi = hour.phi_h_max_w if phi_un > 0.0 else hour.phi_c_max_w
        limited = True

    final = calculate_temperatures_for_power(
        network=network,
        hour=hour,
        theta_m_t_prev_deg_c=theta_m_t_prev_deg_c,
        phi_hc_nd_w=final_phi,
    )
    return AnnexCHourResult(
        phi_hc_nd_ac_w=final_phi,
        q_hc_nd_mj=0.036 * final_phi,
        theta_air_ac_deg_c=final.theta_air_deg_c,
        theta_op_ac_deg_c=final.theta_op_deg_c,
        theta_s_deg_c=final.theta_s_deg_c,
        theta_m_t_deg_c=final.theta_m_t_deg_c,
        theta_m_avg_deg_c=final.theta_m_avg_deg_c,
        mode=mode,
        limited_by_available_power=limited,
        unrestricted_phi_hc_nd_w=phi_un,
        free_floating_theta_air_deg_c=free.theta_air_deg_c,
        free_floating_theta_op_deg_c=free.theta_op_deg_c,
    )


def simulate_annex_c(
    *,
    network: AnnexCNetwork,
    hours: Sequence[AnnexCHourInput],
    theta_m_t_initial_deg_c: float,
    control_node: TemperatureControlNode = "air",
) -> list[AnnexCHourResult]:
    """Run Annex C.4 sequentially over an hourly input series."""
    theta_m_t = _finite("theta_m_t_initial_deg_c", theta_m_t_initial_deg_c)
    results: list[AnnexCHourResult] = []
    for hour in hours:
        result = calculate_actual_load_one_hour(
            network=network,
            hour=hour,
            theta_m_t_prev_deg_c=theta_m_t,
            control_node=control_node,
        )
        results.append(result)
        theta_m_t = result.theta_m_t_deg_c
    return results


def sum_energy_kwh(results: Sequence[AnnexCHourResult]) -> dict[str, float]:
    """Aggregate hourly Annex C results into heating/cooling kWh.

    ISO 13790 Annex C returns positive Q for heating and negative Q for cooling.
    This helper reports heating as positive kWh and cooling as negative kWh, matching
    the sign convention of Annex J Table J.3.
    """
    heating_kwh = 0.0
    cooling_kwh = 0.0
    for r in results:
        q_kwh = r.phi_hc_nd_ac_w / 1000.0  # one-hour time step
        if q_kwh >= 0:
            heating_kwh += q_kwh
        else:
            cooling_kwh += q_kwh
    return {"heating_kwh": heating_kwh, "cooling_kwh": cooling_kwh, "net_kwh": heating_kwh + cooling_kwh}


IMPLEMENTED_ANNEX_C_IDS = {
    "EQ_63", "EQ_64", "EQ_65", "EQ_66",
    "EQ_C_1", "EQ_C_2", "EQ_C_3", "EQ_C_4", "EQ_C_5", "EQ_C_6", "EQ_C_7",
    "EQ_C_8", "EQ_C_9", "EQ_C_10", "EQ_C_11", "EQ_C_12", "EQ_C_13",
}
