"""ISO 13790:2008 Annex E special elements.

Audit-oriented implementation of Annex E, equations E.1--E.21 and
Tables E.1--E.2.  The module keeps all material, climate, shading and
national-choice inputs explicit; it does not hide default values.

Implemented source references
-----------------------------
- Annex E.2.3.3, Eq. (E.1)--(E.3): unconditioned sunspace solar gains.
- Annex E.3.2.4, Eq. (E.4)--(E.8): opaque elements with transparent insulation.
- Annex E.4.1.3, Eq. (E.9)--(E.14): ventilated solar-wall heat transfer.
- Annex E.4.2.3, Eq. (E.15)--(E.18): ventilated solar-wall solar gains.
- Annex E.5.1.2, Eq. (E.19): ventilated envelope heat-recovery efficiency.
- Annex E.5.2.3, Eq. (E.20)--(E.21): ventilated envelope solar gains.
- Table E.1: coefficients for transparent insulation.
- Table E.2: ventilation requirements for the ventilated-envelope method.

Unit convention
---------------
The standard uses W multiplied by megaseconds to obtain MJ for period
quantities. Functions ending in ``_mj`` expect the period duration in
megaseconds unless stated otherwise.
"""
from __future__ import annotations

from dataclasses import dataclass
from math import exp, isfinite, pow
from typing import Iterable, Literal, Mapping, Sequence

OrientationE1 = Literal["S", "SW/SE", "W/E", "NE/NW", "N"]
ShieldingClass = Literal["no_shielding", "moderate", "heavy_shielding"]
CoverType = Literal["opaque_external_layer", "glazing"]


class ISO13790AnnexEValueError(ValueError):
    """Raised when an Annex E input is outside the equation domain."""


def _finite(name: str, value: float) -> float:
    value = float(value)
    if not isfinite(value):
        raise ISO13790AnnexEValueError(f"{name} must be finite, got {value!r}")
    return value


def _non_negative(name: str, value: float) -> float:
    value = _finite(name, value)
    if value < 0.0:
        raise ISO13790AnnexEValueError(f"{name} must be >= 0, got {value!r}")
    return value


def _positive(name: str, value: float) -> float:
    value = _finite(name, value)
    if value <= 0.0:
        raise ISO13790AnnexEValueError(f"{name} must be > 0, got {value!r}")
    return value


def _fraction(name: str, value: float) -> float:
    value = _finite(name, value)
    if not 0.0 <= value <= 1.0:
        raise ISO13790AnnexEValueError(f"{name} must be in [0, 1], got {value!r}")
    return value


TABLE_E1_TRANSPARENT_INSULATION_COEFFICIENTS: Mapping[OrientationE1, tuple[float, ...]] = {
    "S": (-0.105, -0.067, -0.023, 0.042, 0.073, 0.089, 0.094, 0.062, 0.005, -0.054, -0.093, -0.105),
    "SW/SE": (-0.034, -0.027, -0.010, 0.002, 0.022, 0.037, 0.036, 0.013, -0.015, -0.025, -0.034, -0.026),
    "W/E": (0.054, 0.033, 0.016, -0.012, -0.005, -0.002, -0.012, -0.007, -0.001, 0.024, 0.049, 0.052),
    "NE/NW": (0.002, 0.008, 0.016, 0.030, 0.018, 0.013, 0.013, 0.024, 0.033, 0.014, 0.004, 0.000),
    "N": (0.000, 0.000, 0.000, 0.011, 0.021, 0.031, 0.042, 0.012, 0.000, 0.000, 0.000, 0.000),
}

TABLE_E2_VENTILATED_ENVELOPE_REQUIREMENTS: Mapping[ShieldingClass, str] = {
    "no_shielding": "mechanical_exhaust_and_supply",
    "moderate": "mechanical_exhaust_or_supply",
    "heavy_shielding": "no_requirement",
}


@dataclass(frozen=True)
class SunspaceAbsorbingSurface:
    """Absorbing surface in an unconditioned sunspace for Eq. (E.3)."""

    irradiance_w_m2: float
    absorption_factor: float
    area_m2: float
    name: str = "absorbing_surface"

    def absorbed_heat_flow_w(self) -> float:
        return (
            _finite("irradiance_w_m2", self.irradiance_w_m2)
            * _fraction("absorption_factor", self.absorption_factor)
            * _non_negative("area_m2", self.area_m2)
        )


@dataclass(frozen=True)
class VentilatedSolarWallTransmittances:
    """Internal and external transmittances from Eq. (E.11)."""

    u_i_w_m2k: float
    u_e_w_m2k: float


@dataclass(frozen=True)
class VentilatedSolarWallBundle:
    """Convenience bundle for E.4 ventilated solar-wall heat-transfer terms."""

    u_i_w_m2k: float
    u_e_w_m2k: float
    z_w_m2k: float
    k_sw: float
    delta: float
    delta_h_w_k: float
    h_total_w_k: float


# ---------------------------------------------------------------------------
# E.2 Unconditioned sunspaces
# ---------------------------------------------------------------------------

def eq_e1_sunspace_total_solar_gains_mj(q_sd_mj: float, q_si_mj: float) -> float:
    """Annex E Eq. (E.1): total sunspace solar gains into conditioned space."""

    return _finite("q_sd_mj", q_sd_mj) + _finite("q_si_mj", q_si_mj)


def eq_e2_sunspace_direct_solar_gains_mj(
    *,
    f_sh_e: float,
    frame_fraction_e: float,
    g_e: float,
    frame_fraction_w: float,
    g_w: float,
    area_w_m2: float,
    alpha_p: float,
    area_p_m2: float,
    h_p_tot_w_k: float,
    h_p_e_w_k: float,
    irradiance_p_w_m2: float,
    duration_megaseconds: float,
) -> float:
    """Annex E Eq. (E.2): direct gains through transparent and opaque partition parts.

    The period conversion follows the standard's convention: W * Ms = MJ.
    """

    h_p_e = _positive("h_p_e_w_k", h_p_e_w_k)
    bracket_w = (1.0 - _fraction("frame_fraction_w", frame_fraction_w)) * _fraction("g_w", g_w) * _non_negative("area_w_m2", area_w_m2)
    bracket_p = _fraction("alpha_p", alpha_p) * _non_negative("area_p_m2", area_p_m2) * _non_negative("h_p_tot_w_k", h_p_tot_w_k) / h_p_e
    phi_w = (
        _fraction("f_sh_e", f_sh_e)
        * (1.0 - _fraction("frame_fraction_e", frame_fraction_e))
        * _fraction("g_e", g_e)
        * (bracket_w + bracket_p)
        * _finite("irradiance_p_w_m2", irradiance_p_w_m2)
    )
    return phi_w * _non_negative("duration_megaseconds", duration_megaseconds)


def eq_e3_sunspace_indirect_solar_gains_mj(
    *,
    b_tr: float,
    f_sh_e: float,
    frame_fraction_e: float,
    g_e: float,
    absorbing_surfaces: Sequence[SunspaceAbsorbingSurface],
    alpha_p: float,
    area_p_m2: float,
    h_p_tot_w_k: float,
    h_p_e_w_k: float,
    irradiance_p_w_m2: float,
    duration_megaseconds: float,
) -> float:
    """Annex E Eq. (E.3): indirect gains from sunspace-heated absorbing surfaces."""

    h_p_e = _positive("h_p_e_w_k", h_p_e_w_k)
    common = _fraction("f_sh_e", f_sh_e) * (1.0 - _fraction("frame_fraction_e", frame_fraction_e)) * _fraction("g_e", g_e)
    absorbed_w = sum(surface.absorbed_heat_flow_w() for surface in absorbing_surfaces)
    direct_opaque_w = (
        common
        * _fraction("alpha_p", alpha_p)
        * _non_negative("area_p_m2", area_p_m2)
        * _non_negative("h_p_tot_w_k", h_p_tot_w_k)
        / h_p_e
        * _finite("irradiance_p_w_m2", irradiance_p_w_m2)
    )
    useful_indirect_w = (1.0 - _fraction("b_tr", b_tr)) * common * absorbed_w - direct_opaque_w
    return useful_indirect_w * _non_negative("duration_megaseconds", duration_megaseconds)


def sunspace_solar_gains_mj(q_sd_mj: float, q_si_mj: float) -> float:
    """Wrapper for Eq. (E.1)."""

    return eq_e1_sunspace_total_solar_gains_mj(q_sd_mj, q_si_mj)


# ---------------------------------------------------------------------------
# E.3 Opaque elements with transparent insulation
# ---------------------------------------------------------------------------

def eq_e4_transparent_insulation_frame_fraction(area_transparent_insulation_m2: float, total_area_m2: float) -> float:
    """Annex E Eq. (E.4): FF from area covered with transparent insulation and total area."""

    total = _positive("total_area_m2", total_area_m2)
    ff = _non_negative("area_transparent_insulation_m2", area_transparent_insulation_m2) / total
    return _fraction("FF", ff)


def eq_e5_transparent_insulation_transmittances_w_m2k(
    *, r_se_m2k_w: float, r_t_m2k_w: float, r_al_m2k_w: float, r_i_m2k_w: float, r_si_m2k_w: float
) -> tuple[float, float]:
    """Annex E Eq. (E.5): U_te and U for a transparent-insulation element."""

    r_se = _non_negative("r_se_m2k_w", r_se_m2k_w)
    r_t = _non_negative("r_t_m2k_w", r_t_m2k_w)
    r_al = _non_negative("r_al_m2k_w", r_al_m2k_w)
    r_i = _non_negative("r_i_m2k_w", r_i_m2k_w)
    r_si = _non_negative("r_si_m2k_w", r_si_m2k_w)
    u_te = 1.0 / _positive("Rse + Rt + Ral", r_se + r_t + r_al)
    u = 1.0 / _positive("Rse + Rt + Ral + Ri + Rsi", r_se + r_t + r_al + r_i + r_si)
    return u_te, u


def eq_e6_effective_g_transparent_insulation(
    *, alpha: float, g_t_hem: float, c_j_m: float, g_t_perpendicular: float
) -> float:
    """Annex E Eq. (E.6): effective g-value for products with non-negligible transmittance."""

    return _fraction("alpha", alpha) * (
        _finite("g_t_hem", g_t_hem) - _finite("c_j_m", c_j_m) * _finite("g_t_perpendicular", g_t_perpendicular)
    )


def eq_e7_effective_g_transparent_insulation_with_absorber(
    *, r_se_m2k_w: float, r_t_m2k_w: float, r_g_m2k_w: float, g_t_h: float, c_j_m: float, g_t_perpendicular: float
) -> float:
    """Annex E Eq. (E.7): effective g-value for products with negligible transmittance / absorber."""

    r_se = _non_negative("r_se_m2k_w", r_se_m2k_w)
    r_t = _non_negative("r_t_m2k_w", r_t_m2k_w)
    r_g = _non_negative("r_g_m2k_w", r_g_m2k_w)
    factor = (r_se + r_t) / _positive("Rse + Rt + Rg", r_se + r_t + r_g)
    return factor * (_finite("g_t_h", g_t_h) - _finite("c_j_m", c_j_m) * _finite("g_t_perpendicular", g_t_perpendicular))


def eq_e8_transparent_insulation_effective_collecting_area_m2(
    *, area_m2: float, f_sh: float, frame_fraction: float, u_w_m2k: float, u_te_w_m2k: float, g_t_j_m: float
) -> float:
    """Annex E Eq. (E.8): effective collecting area for transparent-insulation element."""

    return (
        _non_negative("area_m2", area_m2)
        * _fraction("f_sh", f_sh)
        * (1.0 - _fraction("frame_fraction", frame_fraction))
        * _non_negative("u_w_m2k", u_w_m2k)
        / _positive("u_te_w_m2k", u_te_w_m2k)
        * _finite("g_t_j_m", g_t_j_m)
    )


def table_e1_coefficient(orientation: OrientationE1, month: int) -> float:
    """Return Table E.1 coefficient for one orientation and calendar month 1--12."""

    if orientation not in TABLE_E1_TRANSPARENT_INSULATION_COEFFICIENTS:
        raise ISO13790AnnexEValueError(f"unknown orientation {orientation!r}")
    if not 1 <= int(month) <= 12:
        raise ISO13790AnnexEValueError(f"month must be in 1..12, got {month!r}")
    return TABLE_E1_TRANSPARENT_INSULATION_COEFFICIENTS[orientation][int(month) - 1]


# ---------------------------------------------------------------------------
# E.4 Ventilated solar walls (Trombe walls)
# ---------------------------------------------------------------------------

def eq_e9_ventilated_solar_wall_heat_transfer_coefficient_w_k(h0_w_k: float, delta_h_w_k: float) -> float:
    """Annex E Eq. (E.9): total heat-transfer coefficient of a ventilated solar wall."""

    return _non_negative("h0_w_k", h0_w_k) + _finite("delta_h_w_k", delta_h_w_k)


def eq_e10_additional_heat_transfer_coefficient_w_k(
    *, rho_c_air_j_m3k: float, q_ve_sw_m3_s: float, u_e_w_m2k: float, u_i_w_m2k: float, delta: float, k_sw: float
) -> float:
    """Annex E Eq. (E.10): additional heat-transfer coefficient for ventilated solar wall."""

    return (
        _positive("rho_c_air_j_m3k", rho_c_air_j_m3k)
        * _positive("q_ve_sw_m3_s", q_ve_sw_m3_s)
        * (_non_negative("u_e_w_m2k", u_e_w_m2k) / _positive("u_i_w_m2k", u_i_w_m2k)) ** 2
        * _finite("delta", delta)
        * _finite("k_sw", k_sw)
    )


def eq_e11_ventilated_solar_wall_transmittances_w_m2k(
    *, r_i_m2k_w: float, r_e_m2k_w: float, r_l_m2k_w: float
) -> VentilatedSolarWallTransmittances:
    """Annex E Eq. (E.11): Ui and Ue of the air-layer construction."""

    r_l_half = _non_negative("r_l_m2k_w", r_l_m2k_w) / 2.0
    u_i = 1.0 / _positive("Ri + Rl/2", _non_negative("r_i_m2k_w", r_i_m2k_w) + r_l_half)
    u_e = 1.0 / _positive("Re + Rl/2", _non_negative("r_e_m2k_w", r_e_m2k_w) + r_l_half)
    return VentilatedSolarWallTransmittances(u_i, u_e)


def eq_e12_delta_ventilation_on_ratio(gamma_al: float) -> float:
    """Annex E Eq. (E.12): delta as function of air-layer gain/load ratio.

    The equation uses powers: 0.3**gamma_al and 0.0003**gamma_al.
    """

    gamma = _non_negative("gamma_al", gamma_al)
    return pow(0.3, gamma) + 0.03 * (pow(0.0003, gamma) - 1.0)


def heat_balance_ratio_air_layer(q_gn_sw: float, q_ht_al: float) -> float:
    """Air-layer heat-balance ratio gamma_al = Q_gn,sw / Q_ht,al."""

    return _finite("q_gn_sw", q_gn_sw) / _positive("q_ht_al", q_ht_al)


def eq_e13_k_sw(*, area_sw_m2: float, z_w_m2k: float, rho_c_air_j_m3k: float, q_ve_sw_m3_s: float) -> float:
    """Annex E Eq. (E.13): ventilated solar wall factor K_sw."""

    exponent = -_non_negative("area_sw_m2", area_sw_m2) * _positive("z_w_m2k", z_w_m2k) / (
        _positive("rho_c_air_j_m3k", rho_c_air_j_m3k) * _positive("q_ve_sw_m3_s", q_ve_sw_m3_s)
    )
    return 1.0 - exp(exponent)


def eq_e14_z_parameter_w_m2k(*, h_c_w_m2k: float, h_r_w_m2k: float, u_i_w_m2k: float, u_e_w_m2k: float) -> float:
    """Annex E Eq. (E.14): Z parameter for ventilated solar walls/envelope elements."""

    h_c = _positive("h_c_w_m2k", h_c_w_m2k)
    h_r = _non_negative("h_r_w_m2k", h_r_w_m2k)
    denominator = h_r / (h_c * (h_c + 2.0 * h_r)) + 1.0 / (_positive("u_i_w_m2k", u_i_w_m2k) + _positive("u_e_w_m2k", u_e_w_m2k))
    return 1.0 / _positive("1/Z denominator", denominator)


def eq_e15_solar_wall_collecting_area_opaque_layer_m2(
    *, area_sw_m2: float, alpha: float, f_sh: float, frame_fraction: float, u0_w_m2k: float,
    h_e_w_m2k: float, u_i_w_m2k: float, rho_c_air_j_m3k: float, q_ve_sw_m3_s: float, k_sw: float, omega: float
) -> float:
    """Annex E Eq. (E.15): solar-wall Asol with opaque external layer."""

    area = _non_negative("area_sw_m2", area_sw_m2)
    u0 = _non_negative("u0_w_m2k", u0_w_m2k)
    bracket = 1.0 + (u0 / (_positive("u_i_w_m2k", u_i_w_m2k) ** 2)) * _positive("rho_c_air_j_m3k", rho_c_air_j_m3k) * _positive("q_ve_sw_m3_s", q_ve_sw_m3_s) / _positive("area_sw_m2", area) * _finite("k_sw", k_sw) * _fraction("omega", omega)
    return area * _fraction("alpha", alpha) * _fraction("f_sh", f_sh) * (1.0 - _fraction("frame_fraction", frame_fraction)) * u0 / _positive("h_e_w_m2k", h_e_w_m2k) * bracket


def eq_e16_omega_solar_radiation_open_air_layer(gamma_al: float) -> float:
    """Annex E Eq. (E.16): omega as function of air-layer heat-balance ratio."""

    gamma = _non_negative("gamma_al", gamma_al)
    return 1.0 - exp(-2.2 * gamma)


def eq_e17_u0_wall_transmittance_w_m2k(*, r_i_m2k_w: float, r_l_m2k_w: float, r_e_m2k_w: float) -> float:
    """Annex E Eq. (E.17): U0 for wall with air layer not ventilated."""

    return 1.0 / _positive(
        "Ri + Rl + Re",
        _non_negative("r_i_m2k_w", r_i_m2k_w) + _non_negative("r_l_m2k_w", r_l_m2k_w) + _non_negative("r_e_m2k_w", r_e_m2k_w),
    )


def eq_e18_solar_wall_collecting_area_glazing_m2(
    *, area_sw_m2: float, alpha: float, f_sh: float, frame_factor: float, g_w: float,
    u0_w_m2k: float, r_e_m2k_w: float, r_i_m2k_w: float, u_i_w_m2k: float, u_e_w_m2k: float,
    rho_c_air_j_m3k: float, q_ve_sw_m3_s: float, k_sw: float, omega: float
) -> float:
    """Annex E Eq. (E.18): solar-wall Asol with air layer covered by glazing.

    The factor is named ``frame_factor`` because Annex E prints ``F_F`` here.
    """

    area = _positive("area_sw_m2", area_sw_m2)
    u0 = _non_negative("u0_w_m2k", u0_w_m2k)
    u_i = _positive("u_i_w_m2k", u_i_w_m2k)
    u_e = _positive("u_e_w_m2k", u_e_w_m2k)
    bracket = u0 * _non_negative("r_e_m2k_w", r_e_m2k_w) + (u0 ** 2 * _non_negative("r_i_m2k_w", r_i_m2k_w) / (u_i * u_e)) * _positive("rho_c_air_j_m3k", rho_c_air_j_m3k) * _positive("q_ve_sw_m3_s", q_ve_sw_m3_s) / area * _finite("k_sw", k_sw) * _fraction("omega", omega)
    return area * _fraction("alpha", alpha) * _fraction("f_sh", f_sh) * _fraction("frame_factor", frame_factor) * _fraction("g_w", g_w) * bracket


def ventilated_solar_wall_bundle(
    *, h0_w_k: float, area_sw_m2: float, r_i_m2k_w: float, r_e_m2k_w: float, r_l_m2k_w: float,
    h_c_w_m2k: float, h_r_w_m2k: float, rho_c_air_j_m3k: float, q_ve_sw_m3_s: float, gamma_al: float
) -> VentilatedSolarWallBundle:
    """Convenience path through Eq. (E.9)--(E.14)."""

    trans = eq_e11_ventilated_solar_wall_transmittances_w_m2k(r_i_m2k_w=r_i_m2k_w, r_e_m2k_w=r_e_m2k_w, r_l_m2k_w=r_l_m2k_w)
    z = eq_e14_z_parameter_w_m2k(h_c_w_m2k=h_c_w_m2k, h_r_w_m2k=h_r_w_m2k, u_i_w_m2k=trans.u_i_w_m2k, u_e_w_m2k=trans.u_e_w_m2k)
    k = eq_e13_k_sw(area_sw_m2=area_sw_m2, z_w_m2k=z, rho_c_air_j_m3k=rho_c_air_j_m3k, q_ve_sw_m3_s=q_ve_sw_m3_s)
    delta = eq_e12_delta_ventilation_on_ratio(gamma_al)
    delta_h = eq_e10_additional_heat_transfer_coefficient_w_k(rho_c_air_j_m3k=rho_c_air_j_m3k, q_ve_sw_m3_s=q_ve_sw_m3_s, u_e_w_m2k=trans.u_e_w_m2k, u_i_w_m2k=trans.u_i_w_m2k, delta=delta, k_sw=k)
    h_total = eq_e9_ventilated_solar_wall_heat_transfer_coefficient_w_k(h0_w_k, delta_h)
    return VentilatedSolarWallBundle(trans.u_i_w_m2k, trans.u_e_w_m2k, z, k, delta, delta_h, h_total)


# ---------------------------------------------------------------------------
# E.5 Ventilated envelope elements
# ---------------------------------------------------------------------------

def eq_e19_equivalent_heat_exchanger_efficiency(*, u0_w_m2k: float, u_i_w_m2k: float, u_e_w_m2k: float, k_sw: float) -> float:
    """Annex E Eq. (E.19): equivalent air-to-air heat exchanger efficiency."""

    return (_non_negative("u0_w_m2k", u0_w_m2k) ** 2) / (_positive("u_i_w_m2k", u_i_w_m2k) * _positive("u_e_w_m2k", u_e_w_m2k)) * _finite("k_sw", k_sw)


def table_e2_requirement(shielding_class: ShieldingClass) -> str:
    """Return Table E.2 ventilation requirement for the method applicability."""

    if shielding_class not in TABLE_E2_VENTILATED_ENVELOPE_REQUIREMENTS:
        raise ISO13790AnnexEValueError(f"unknown shielding class {shielding_class!r}")
    return TABLE_E2_VENTILATED_ENVELOPE_REQUIREMENTS[shielding_class]


def eq_e20_ventilated_envelope_collecting_area_opaque_layer_m2(
    *, area_m2: float, alpha: float, f_sh: float, frame_fraction: float, u0_w_m2k: float,
    h_e_w_m2k: float, u_i_w_m2k: float, rho_c_air_j_m3k: float, q_ve_sw_m3_s: float, k_sw: float
) -> float:
    """Annex E Eq. (E.20): ventilated envelope Asol with opaque external layer."""

    area = _positive("area_m2", area_m2)
    u0 = _non_negative("u0_w_m2k", u0_w_m2k)
    bracket = 1.0 + (u0 / (_positive("u_i_w_m2k", u_i_w_m2k) ** 2)) * _positive("rho_c_air_j_m3k", rho_c_air_j_m3k) * _positive("q_ve_sw_m3_s", q_ve_sw_m3_s) / area * _finite("k_sw", k_sw)
    return area * _fraction("alpha", alpha) * _fraction("f_sh", f_sh) * (1.0 - _fraction("frame_fraction", frame_fraction)) * u0 / _positive("h_e_w_m2k", h_e_w_m2k) * bracket


def eq_e21_ventilated_envelope_collecting_area_glazing_m2(
    *, area_m2: float, alpha: float, f_sh: float, frame_fraction: float, g_w: float,
    u0_w_m2k: float, r_e_m2k_w: float, r_i_m2k_w: float, u_i_w_m2k: float, u_e_w_m2k: float,
    rho_c_air_j_m3k: float, q_ve_sw_m3_s: float, k_sw: float
) -> float:
    """Annex E Eq. (E.21): ventilated envelope Asol with air layer covered by glazing."""

    area = _positive("area_m2", area_m2)
    u0 = _non_negative("u0_w_m2k", u0_w_m2k)
    bracket = u0 * _non_negative("r_e_m2k_w", r_e_m2k_w) + (u0 ** 2 * _non_negative("r_i_m2k_w", r_i_m2k_w) / (_positive("u_i_w_m2k", u_i_w_m2k) * _positive("u_e_w_m2k", u_e_w_m2k))) * _positive("rho_c_air_j_m3k", rho_c_air_j_m3k) * _positive("q_ve_sw_m3_s", q_ve_sw_m3_s) / area * _finite("k_sw", k_sw)
    return area * _fraction("alpha", alpha) * _fraction("f_sh", f_sh) * (1.0 - _fraction("frame_fraction", frame_fraction)) * _fraction("g_w", g_w) * bracket


IMPLEMENTED_ANNEX_E_EQUATION_IDS = {f"EQ_E_{i}" for i in range(1, 22)}
IMPLEMENTED_ANNEX_E_TABLE_IDS = {"TABLE_E_1", "TABLE_E_2"}


def run_annex_e_self_checks():
    """Run deterministic checks for Annex E implementation."""

    qsd = eq_e2_sunspace_direct_solar_gains_mj(
        f_sh_e=0.8,
        frame_fraction_e=0.2,
        g_e=0.7,
        frame_fraction_w=0.25,
        g_w=0.6,
        area_w_m2=4.0,
        alpha_p=0.7,
        area_p_m2=8.0,
        h_p_tot_w_k=2.0,
        h_p_e_w_k=4.0,
        irradiance_p_w_m2=100.0,
        duration_megaseconds=2.0,
    )
    qsi = eq_e3_sunspace_indirect_solar_gains_mj(
        b_tr=0.4,
        f_sh_e=0.8,
        frame_fraction_e=0.2,
        g_e=0.7,
        absorbing_surfaces=[SunspaceAbsorbingSurface(100.0, 0.6, 10.0), SunspaceAbsorbingSurface(50.0, 0.8, 5.0)],
        alpha_p=0.7,
        area_p_m2=8.0,
        h_p_tot_w_k=2.0,
        h_p_e_w_k=4.0,
        irradiance_p_w_m2=100.0,
        duration_megaseconds=2.0,
    )
    qss = eq_e1_sunspace_total_solar_gains_mj(qsd, qsi)
    ff_ti = eq_e4_transparent_insulation_frame_fraction(6.0, 10.0)
    u_te, u = eq_e5_transparent_insulation_transmittances_w_m2k(r_se_m2k_w=0.04, r_t_m2k_w=0.5, r_al_m2k_w=0.17, r_i_m2k_w=2.0, r_si_m2k_w=0.13)
    c_s_jan = table_e1_coefficient("S", 1)
    g_eff = eq_e6_effective_g_transparent_insulation(alpha=0.9, g_t_hem=0.55, c_j_m=c_s_jan, g_t_perpendicular=0.65)
    g_abs = eq_e7_effective_g_transparent_insulation_with_absorber(r_se_m2k_w=0.04, r_t_m2k_w=0.5, r_g_m2k_w=0.1, g_t_h=0.5, c_j_m=c_s_jan, g_t_perpendicular=0.65)
    asol_ti = eq_e8_transparent_insulation_effective_collecting_area_m2(area_m2=10.0, f_sh=0.9, frame_fraction=0.2, u_w_m2k=u, u_te_w_m2k=u_te, g_t_j_m=g_eff)
    uiue = eq_e11_ventilated_solar_wall_transmittances_w_m2k(r_i_m2k_w=1.5, r_e_m2k_w=0.2, r_l_m2k_w=0.15)
    z = eq_e14_z_parameter_w_m2k(h_c_w_m2k=3.0, h_r_w_m2k=5.0, u_i_w_m2k=uiue.u_i_w_m2k, u_e_w_m2k=uiue.u_e_w_m2k)
    k = eq_e13_k_sw(area_sw_m2=12.0, z_w_m2k=z, rho_c_air_j_m3k=1200.0, q_ve_sw_m3_s=0.05)
    delta = eq_e12_delta_ventilation_on_ratio(1.0)
    delta_h = eq_e10_additional_heat_transfer_coefficient_w_k(rho_c_air_j_m3k=1200.0, q_ve_sw_m3_s=0.05, u_e_w_m2k=uiue.u_e_w_m2k, u_i_w_m2k=uiue.u_i_w_m2k, delta=delta, k_sw=k)
    h = eq_e9_ventilated_solar_wall_heat_transfer_coefficient_w_k(20.0, delta_h)
    gamma = heat_balance_ratio_air_layer(500.0, 1000.0)
    omega = eq_e16_omega_solar_radiation_open_air_layer(gamma)
    u0 = eq_e17_u0_wall_transmittance_w_m2k(r_i_m2k_w=1.5, r_l_m2k_w=0.15, r_e_m2k_w=0.2)
    asol_sw_opaque = eq_e15_solar_wall_collecting_area_opaque_layer_m2(area_sw_m2=12.0, alpha=0.8, f_sh=0.9, frame_fraction=0.1, u0_w_m2k=u0, h_e_w_m2k=25.0, u_i_w_m2k=uiue.u_i_w_m2k, rho_c_air_j_m3k=1200.0, q_ve_sw_m3_s=0.05, k_sw=k, omega=omega)
    asol_sw_glazing = eq_e18_solar_wall_collecting_area_glazing_m2(area_sw_m2=12.0, alpha=0.8, f_sh=0.9, frame_factor=0.9, g_w=0.7, u0_w_m2k=u0, r_e_m2k_w=0.2, r_i_m2k_w=1.5, u_i_w_m2k=uiue.u_i_w_m2k, u_e_w_m2k=uiue.u_e_w_m2k, rho_c_air_j_m3k=1200.0, q_ve_sw_m3_s=0.05, k_sw=k, omega=omega)
    eta_v = eq_e19_equivalent_heat_exchanger_efficiency(u0_w_m2k=u0, u_i_w_m2k=uiue.u_i_w_m2k, u_e_w_m2k=uiue.u_e_w_m2k, k_sw=k)
    asol_env_opaque = eq_e20_ventilated_envelope_collecting_area_opaque_layer_m2(area_m2=12.0, alpha=0.8, f_sh=0.9, frame_fraction=0.1, u0_w_m2k=u0, h_e_w_m2k=25.0, u_i_w_m2k=uiue.u_i_w_m2k, rho_c_air_j_m3k=1200.0, q_ve_sw_m3_s=0.05, k_sw=k)
    asol_env_glazing = eq_e21_ventilated_envelope_collecting_area_glazing_m2(area_m2=12.0, alpha=0.8, f_sh=0.9, frame_fraction=0.1, g_w=0.7, u0_w_m2k=u0, r_e_m2k_w=0.2, r_i_m2k_w=1.5, u_i_w_m2k=uiue.u_i_w_m2k, u_e_w_m2k=uiue.u_e_w_m2k, rho_c_air_j_m3k=1200.0, q_ve_sw_m3_s=0.05, k_sw=k)
    bundle = ventilated_solar_wall_bundle(h0_w_k=20.0, area_sw_m2=12.0, r_i_m2k_w=1.5, r_e_m2k_w=0.2, r_l_m2k_w=0.15, h_c_w_m2k=3.0, h_r_w_m2k=5.0, rho_c_air_j_m3k=1200.0, q_ve_sw_m3_s=0.05, gamma_al=1.0)

    checks = [
        {"check": "table_e1_coefficient_s_january", "pass": c_s_jan == -0.105},
        {"check": "table_e2_heavy_shielding", "pass": table_e2_requirement("heavy_shielding") == "no_requirement"},
        {"check": "eq_e1_e2_e3_sunspace_path", "pass": qsd > 0.0 and qss == qsd + qsi},
        {"check": "eq_e4_frame_fraction", "pass": abs(ff_ti - 0.6) < 1e-12},
        {"check": "eq_e5_transmittances", "pass": u_te > u > 0.0},
        {"check": "eq_e6_e7_g_values", "pass": g_eff > 0.0 and g_abs > 0.0},
        {"check": "eq_e8_collecting_area", "pass": asol_ti > 0.0},
        {"check": "eq_e9_to_e14_solar_wall_heat_transfer", "pass": uiue.u_i_w_m2k > 0.0 and uiue.u_e_w_m2k > 0.0 and z > 0.0 and 0.0 < k < 1.0 and delta > 0.0 and h > 20.0},
        {"check": "eq_e16_e17", "pass": 0.0 < omega < 1.0 and u0 > 0.0},
        {"check": "eq_e15_e18_solar_wall_collecting_areas", "pass": asol_sw_opaque > 0.0 and asol_sw_glazing > 0.0},
        {"check": "eq_e19_efficiency", "pass": eta_v >= 0.0},
        {"check": "eq_e20_e21_ventilated_envelope_collecting_areas", "pass": asol_env_opaque > 0.0 and asol_env_glazing > 0.0},
        {"check": "bundle_consistency", "pass": bundle.h_total_w_k == h and bundle.k_sw == k},
    ]
    return {
        "implemented_annex_e_equation_ids": sorted(IMPLEMENTED_ANNEX_E_EQUATION_IDS),
        "implemented_annex_e_equation_count": len(IMPLEMENTED_ANNEX_E_EQUATION_IDS),
        "implemented_annex_e_table_ids": sorted(IMPLEMENTED_ANNEX_E_TABLE_IDS),
        "implemented_annex_e_table_count": len(IMPLEMENTED_ANNEX_E_TABLE_IDS),
        "checks": checks,
        "all_checks_pass": all(c["pass"] for c in checks),
        "sample_values": {
            "qsd_mj": qsd,
            "qsi_mj": qsi,
            "qss_mj": qss,
            "u_te_w_m2k": u_te,
            "u_w_m2k": u,
            "g_eff": g_eff,
            "g_abs": g_abs,
            "asol_ti_m2": asol_ti,
            "u_i_w_m2k": uiue.u_i_w_m2k,
            "u_e_w_m2k": uiue.u_e_w_m2k,
            "z_w_m2k": z,
            "k_sw": k,
            "delta": delta,
            "delta_h_w_k": delta_h,
            "h_total_w_k": h,
            "omega": omega,
            "u0_w_m2k": u0,
            "asol_sw_opaque_m2": asol_sw_opaque,
            "asol_sw_glazing_m2": asol_sw_glazing,
            "eta_v": eta_v,
            "asol_env_opaque_m2": asol_env_opaque,
            "asol_env_glazing_m2": asol_env_glazing,
        },
    }
