"""ISO 13790:2008 Annex I utilization-factor explanations/derivations.

Annex I is informative. It explains the monthly/seasonal gain and loss
utilization-factor method, gives black-box derivation equations for extracting
monthly heat-transfer/gain terms from detailed dynamic simulations, conversion
from monthly to seasonal utilization factors, fixed season boundary checks, and
relations between overheating and the gain utilization factor.

Implemented source references
-----------------------------
- Annex I.2.2, Eq. (I.1)--(I.7): reduced and full heat-balance equations.
- Annex I.3.3, Eq. (I.8)--(I.9): black-box detailed-simulation extraction.
- Annex I.3.4, Eq. (I.10)--(I.12): utilization factors and heat-balance ratios.
- Annex I.3.5, Eq. (I.13)--(I.14): monthly-to-seasonal conversion.
- Annex I.3.6, Eq. (I.15)--(I.16): fixed heating/cooling season conditions.
- Annex I.4, Eq. (I.17)--(I.26): overheating and gain-utilization relations.
- Annex I.5, Eq. (I.27)--(I.28): contrast with degree-day/degree-hour method.

Audit notes
-----------
The equations are kept separate from Clause 12's normative utilization-factor
formulae. Annex I derives and explains; Clause 12 provides the prescribed
calculation values used by the main monthly/seasonal method.
"""
from __future__ import annotations

from dataclasses import dataclass
from math import isfinite
from typing import Iterable, Sequence


class ISO13790AnnexIValueError(ValueError):
    """Raised when an Annex I input is outside its valid domain."""


def _finite(name: str, value: float) -> float:
    value = float(value)
    if not isfinite(value):
        raise ISO13790AnnexIValueError(f"{name} must be finite, got {value!r}")
    return value


def _positive(name: str, value: float) -> float:
    value = _finite(name, value)
    if value <= 0.0:
        raise ISO13790AnnexIValueError(f"{name} must be > 0, got {value!r}")
    return value


def _non_negative(name: str, value: float) -> float:
    value = _finite(name, value)
    if value < 0.0:
        raise ISO13790AnnexIValueError(f"{name} must be >= 0, got {value!r}")
    return value


def _same_non_empty_length(*series: Sequence[float]) -> None:
    if not series:
        raise ISO13790AnnexIValueError("at least one series is required")
    n = len(series[0])
    if n == 0 or any(len(s) != n for s in series):
        raise ISO13790AnnexIValueError("all series must have the same non-zero length")


def _sum_finite(name: str, values: Iterable[float]) -> float:
    total = 0.0
    count = 0
    for count, value in enumerate(values, start=1):
        total += _finite(f"{name}[{count - 1}]", value)
    if count == 0:
        raise ISO13790AnnexIValueError(f"{name} must not be empty")
    return total


# Annex I has figures but no tables. This registry exists for report symmetry.
IMPLEMENTED_ANNEX_I_TABLE_IDS: set[str] = set()


# ---------------------------------------------------------------------------
# Annex I.2.2: reduced and full energy-balance equations
# ---------------------------------------------------------------------------


def eq_i1_heating_need_reduced(q_h_ht: float, eta_h_gn: float, q_h_gn: float) -> float:
    """Annex I Eq. (I.1): reduced monthly/seasonal heating need.

    Units are inherited from the two energy inputs. For strict standard use use
    MJ; other units may be used only if both energy terms use the same unit.
    """
    return _finite("q_h_ht", q_h_ht) - _finite("eta_h_gn", eta_h_gn) * _finite("q_h_gn", q_h_gn)


def eq_i2_cooling_need_reduced(q_c_gn: float, eta_c_ls: float, q_c_ht: float) -> float:
    """Annex I Eq. (I.2): reduced monthly/seasonal cooling need."""
    return _finite("q_c_gn", q_c_gn) - _finite("eta_c_ls", eta_c_ls) * _finite("q_c_ht", q_c_ht)


def eq_i3_total_heat_transfer_mj(
    q_tr_mj: float | None = None,
    q_ve_mj: float | None = None,
    *,
    h_tr_adj_w_k: float | None = None,
    h_ve_adj_w_k: float | None = None,
    theta_int_set_deg_c: float | None = None,
    theta_e_deg_c: float | None = None,
    duration_megaseconds: float | None = None,
) -> float:
    """Annex I Eq. (I.3): total monthly heat transfer.

    Either pass ``q_tr_mj`` and ``q_ve_mj`` directly, or pass the heat-transfer
    coefficients, temperatures and duration in megaseconds. Since W·Ms = MJ,
    the latter path returns MJ.
    """
    if q_tr_mj is not None or q_ve_mj is not None:
        if q_tr_mj is None or q_ve_mj is None:
            raise ISO13790AnnexIValueError("q_tr_mj and q_ve_mj must be supplied together")
        return _finite("q_tr_mj", q_tr_mj) + _finite("q_ve_mj", q_ve_mj)
    required = {
        "h_tr_adj_w_k": h_tr_adj_w_k,
        "h_ve_adj_w_k": h_ve_adj_w_k,
        "theta_int_set_deg_c": theta_int_set_deg_c,
        "theta_e_deg_c": theta_e_deg_c,
        "duration_megaseconds": duration_megaseconds,
    }
    if any(v is None for v in required.values()):
        missing = [k for k, v in required.items() if v is None]
        raise ISO13790AnnexIValueError(f"missing inputs for coefficient path: {missing}")
    h_total = _finite("h_tr_adj_w_k", h_tr_adj_w_k) + _finite("h_ve_adj_w_k", h_ve_adj_w_k)
    return h_total * (_finite("theta_int_set_deg_c", theta_int_set_deg_c) - _finite("theta_e_deg_c", theta_e_deg_c)) * _non_negative("duration_megaseconds", duration_megaseconds)


def eq_i4_total_heat_gains(q_int_mj: float, q_sol_mj: float) -> float:
    """Annex I Eq. (I.4): total heat gains."""
    return _finite("q_int_mj", q_int_mj) + _finite("q_sol_mj", q_sol_mj)


def eq_i5_real_heat_transfer_heating_mj(
    h_tr_adj_w_k: float,
    h_ve_adj_w_k: float,
    theta_int_mn_deg_c: float,
    theta_e_deg_c: float,
    duration_megaseconds: float,
) -> float:
    """Annex I Eq. (I.5): real heat transfer for heating mode."""
    h_total = _finite("h_tr_adj_w_k", h_tr_adj_w_k) + _finite("h_ve_adj_w_k", h_ve_adj_w_k)
    return h_total * (_finite("theta_int_mn_deg_c", theta_int_mn_deg_c) - _finite("theta_e_deg_c", theta_e_deg_c)) * _non_negative("duration_megaseconds", duration_megaseconds)


def eq_i6_heating_need_full(q_h_ht_real_mj: float, q_h_gn_mj: float) -> float:
    """Annex I Eq. (I.6): full monthly heating balance using real heat transfer."""
    return _finite("q_h_ht_real_mj", q_h_ht_real_mj) - _finite("q_h_gn_mj", q_h_gn_mj)


def eq_i7_cooling_need_full(q_c_gn_mj: float, q_c_ht_real_mj: float) -> float:
    """Annex I Eq. (I.7): full monthly cooling balance using real heat transfer."""
    return _finite("q_c_gn_mj", q_c_gn_mj) - _finite("q_c_ht_real_mj", q_c_ht_real_mj)


# ---------------------------------------------------------------------------
# Annex I.3.3--I.3.5: black-box extraction and utilization-factor derivation
# ---------------------------------------------------------------------------


@dataclass(frozen=True)
class BlackBoxHeatTransfer:
    """Annex I Eq. (I.8) result bundle."""

    q_h_ht_mj: float
    q_c_ht_mj: float


@dataclass(frozen=True)
class BlackBoxHeatGains:
    """Annex I Eq. (I.9) result bundle."""

    q_h_gn_mj: float
    q_c_gn_mj: float


def eq_i8_black_box_heat_transfer(q_h_nd_1_mj: float, q_c_nd_1_mj: float) -> BlackBoxHeatTransfer:
    """Annex I Eq. (I.8): heat-transfer extraction from black-box case 1."""
    return BlackBoxHeatTransfer(q_h_ht_mj=_finite("q_h_nd_1_mj", q_h_nd_1_mj), q_c_ht_mj=_finite("q_c_nd_1_mj", q_c_nd_1_mj))


def eq_i9_black_box_heat_gains(
    q_h_nd_2_mj: float,
    q_h_nd_3_mj: float,
    q_c_nd_2_mj: float,
    q_c_nd_3_mj: float,
) -> BlackBoxHeatGains:
    """Annex I Eq. (I.9): heat-gain extraction from black-box cases 2 and 3."""
    return BlackBoxHeatGains(
        q_h_gn_mj=_finite("q_h_nd_3_mj", q_h_nd_3_mj) - _finite("q_h_nd_2_mj", q_h_nd_2_mj),
        q_c_gn_mj=_finite("q_c_nd_2_mj", q_c_nd_2_mj) - _finite("q_c_nd_3_mj", q_c_nd_3_mj),
    )


def eq_i10_gain_utilization_factor_heating_from_simulation(
    q_h_ht_mj: float,
    q_h_nd_0_mj: float,
    q_h_gn_mj: float,
) -> float:
    """Annex I Eq. (I.10): heating gain utilization factor from simulation."""
    return (_finite("q_h_ht_mj", q_h_ht_mj) - _finite("q_h_nd_0_mj", q_h_nd_0_mj)) / _positive("q_h_gn_mj", q_h_gn_mj)


def eq_i11_loss_utilization_factor_cooling_from_simulation(
    q_c_gn_mj: float,
    q_c_nd_0_mj: float,
    q_c_ht_mj: float,
) -> float:
    """Annex I Eq. (I.11): cooling loss utilization factor from simulation."""
    return (_finite("q_c_gn_mj", q_c_gn_mj) - _finite("q_c_nd_0_mj", q_c_nd_0_mj)) / _positive("q_c_ht_mj", q_c_ht_mj)


@dataclass(frozen=True)
class HeatBalanceRatios:
    """Annex I Eq. (I.12) result bundle."""

    gamma_h: float
    gamma_c: float


def eq_i12_heat_balance_ratios(
    q_h_gn_mj: float,
    q_h_ht_mj: float,
    q_c_gn_mj: float,
    q_c_ht_mj: float,
) -> HeatBalanceRatios:
    """Annex I Eq. (I.12): heating and cooling heat-balance ratios.

    Annex I defines the heat-balance ratio as heat gains divided by heat
    transfer. The OCR text in some extracted copies may show ``ls`` where the
    context requires ``ht``; the implementation follows the definition in I.2.3.
    """
    return HeatBalanceRatios(
        gamma_h=_finite("q_h_gn_mj", q_h_gn_mj) / _positive("q_h_ht_mj", q_h_ht_mj),
        gamma_c=_finite("q_c_gn_mj", q_c_gn_mj) / _positive("q_c_ht_mj", q_c_ht_mj),
    )


def eq_i13_seasonal_gain_utilization_heating(
    q_h_ht_m: Sequence[float],
    q_h_nd_m: Sequence[float],
    q_h_gn_m: Sequence[float],
) -> float:
    """Annex I Eq. (I.13): convert monthly heating values to seasonal eta."""
    _same_non_empty_length(q_h_ht_m, q_h_nd_m, q_h_gn_m)
    return (_sum_finite("q_h_ht_m", q_h_ht_m) - _sum_finite("q_h_nd_m", q_h_nd_m)) / _positive("sum(q_h_gn_m)", _sum_finite("q_h_gn_m", q_h_gn_m))


def eq_i14_seasonal_loss_utilization_cooling(
    q_c_gn_m: Sequence[float],
    q_c_nd_m: Sequence[float],
    q_c_ht_m: Sequence[float],
) -> float:
    """Annex I Eq. (I.14): convert monthly cooling values to seasonal eta."""
    _same_non_empty_length(q_c_gn_m, q_c_nd_m, q_c_ht_m)
    return (_sum_finite("q_c_gn_m", q_c_gn_m) - _sum_finite("q_c_nd_m", q_c_nd_m)) / _positive("sum(q_c_ht_m)", _sum_finite("q_c_ht_m", q_c_ht_m))


# ---------------------------------------------------------------------------
# Annex I.3.6: fixed heating/cooling season conditions
# ---------------------------------------------------------------------------


def eq_i15_heating_season_limit_temperature_deg_c(
    theta_i_set_h_day_deg_c: float,
    eta_h_gn_1: float,
    q_gn_day_mj: float,
    h_tr_adj_w_k: float,
    h_ve_adj_w_k: float,
    t_day_megaseconds: float = 0.0864,
) -> float:
    """Annex I Eq. (I.15): external-temperature limit for heating season.

    A day is inside the fixed heating season if the daily external temperature
    is less than or equal to this limit value.
    """
    h_total = _positive("h_tr_adj_w_k + h_ve_adj_w_k", _finite("h_tr_adj_w_k", h_tr_adj_w_k) + _finite("h_ve_adj_w_k", h_ve_adj_w_k))
    return _finite("theta_i_set_h_day_deg_c", theta_i_set_h_day_deg_c) - _finite("eta_h_gn_1", eta_h_gn_1) * _finite("q_gn_day_mj", q_gn_day_mj) / (h_total * _positive("t_day_megaseconds", t_day_megaseconds))


def eq_i15_is_heating_season_day(theta_e_day_deg_c: float, **kwargs: float) -> bool:
    """Boolean check corresponding to Annex I Eq. (I.15)."""
    return _finite("theta_e_day_deg_c", theta_e_day_deg_c) <= eq_i15_heating_season_limit_temperature_deg_c(**kwargs)


def eq_i16_cooling_season_limit_temperature_deg_c(
    theta_int_set_c_day_deg_c: float,
    eta_c_ls_1: float,
    q_gn_day_mj: float,
    h_tr_adj_w_k: float,
    h_ve_adj_w_k: float,
    t_day_megaseconds: float = 0.0864,
) -> float:
    """Annex I Eq. (I.16): external-temperature limit for cooling season.

    A day is inside the fixed cooling season if the daily external temperature
    is greater than or equal to this limit value.
    """
    h_total = _positive("h_tr_adj_w_k + h_ve_adj_w_k", _finite("h_tr_adj_w_k", h_tr_adj_w_k) + _finite("h_ve_adj_w_k", h_ve_adj_w_k))
    eta = _positive("eta_c_ls_1", eta_c_ls_1)
    return _finite("theta_int_set_c_day_deg_c", theta_int_set_c_day_deg_c) + _finite("q_gn_day_mj", q_gn_day_mj) / (eta * h_total * _positive("t_day_megaseconds", t_day_megaseconds))


def eq_i16_is_cooling_season_day(theta_e_day_deg_c: float, **kwargs: float) -> bool:
    """Boolean check corresponding to Annex I Eq. (I.16)."""
    return _finite("theta_e_day_deg_c", theta_e_day_deg_c) >= eq_i16_cooling_season_limit_temperature_deg_c(**kwargs)


# ---------------------------------------------------------------------------
# Annex I.4: overheating / gain-utilization relations
# ---------------------------------------------------------------------------


def eq_i17_real_heat_transfer_heating_mj(
    h_tr_adj_w_k: float,
    h_ve_adj_w_k: float,
    theta_int_mn_deg_c: float,
    theta_e_deg_c: float,
    duration_megaseconds: float,
) -> float:
    """Annex I Eq. (I.17): real heat transfer in overheating discussion."""
    return eq_i5_real_heat_transfer_heating_mj(
        h_tr_adj_w_k=h_tr_adj_w_k,
        h_ve_adj_w_k=h_ve_adj_w_k,
        theta_int_mn_deg_c=theta_int_mn_deg_c,
        theta_e_deg_c=theta_e_deg_c,
        duration_megaseconds=duration_megaseconds,
    )


def eq_i18_accumulated_overtemperature_kh(
    theta_int_mn_deg_c: float,
    theta_int_h_set_deg_c: float,
    duration_megaseconds: float,
) -> float:
    """Annex I Eq. (I.18): accumulated overtemperature in K·h.

    The standard uses duration in megaseconds in the monthly equations;
    division by 0.0036 converts K·Ms to K·h.
    """
    return (_finite("theta_int_mn_deg_c", theta_int_mn_deg_c) - _finite("theta_int_h_set_deg_c", theta_int_h_set_deg_c)) * _non_negative("duration_megaseconds", duration_megaseconds) / 0.0036


def eq_i19_relative_overtemperature(
    theta_int_mn_deg_c: float,
    theta_e_deg_c: float,
    theta_int_set_h_deg_c: float,
) -> float:
    """Annex I Eq. (I.19): relative overtemperature ``dTR,H``."""
    denominator = _finite("theta_int_set_h_deg_c", theta_int_set_h_deg_c) - _finite("theta_e_deg_c", theta_e_deg_c)
    if denominator == 0.0:
        raise ISO13790AnnexIValueError("theta_int_set_h_deg_c - theta_e_deg_c must not be zero")
    return (_finite("theta_int_mn_deg_c", theta_int_mn_deg_c) - _finite("theta_e_deg_c", theta_e_deg_c)) / denominator


def eq_i20_real_heat_transfer_from_dtr(q_h_ht_mj: float, dtr_h: float) -> float:
    """Annex I Eq. (I.20): real heat transfer from relative overtemperature."""
    return _finite("q_h_ht_mj", q_h_ht_mj) * _finite("dtr_h", dtr_h)


def eq_i21_extra_heat_transfer_from_overtemperature_mj(
    h_tr_adj_w_k: float,
    h_ve_adj_w_k: float,
    tao_h_kh: float,
) -> float:
    """Annex I Eq. (I.21): extra real heat transfer due to overtemperature."""
    h_total = _finite("h_tr_adj_w_k", h_tr_adj_w_k) + _finite("h_ve_adj_w_k", h_ve_adj_w_k)
    return h_total * 0.0036 * _finite("tao_h_kh", tao_h_kh)


def eq_i22_heating_need_real_balance(q_h_ht_real_mj: float, q_h_gn_mj: float) -> float:
    """Annex I Eq. (I.22): heating need from real loss minus gains."""
    return _finite("q_h_ht_real_mj", q_h_ht_real_mj) - _finite("q_h_gn_mj", q_h_gn_mj)


def eq_i23_extra_heat_transfer_from_non_utilized_gains_mj(eta_h_gn: float, q_h_gn_mj: float) -> float:
    """Annex I Eq. (I.23): non-utilized gains as extra heat transfer."""
    return (1.0 - _finite("eta_h_gn", eta_h_gn)) * _finite("q_h_gn_mj", q_h_gn_mj)


def eq_i24_relative_overtemperature_from_eta(gamma_h: float, eta_h_gn: float) -> float:
    """Annex I Eq. (I.24): ``dTR,H`` from heat-balance ratio and eta."""
    return _finite("gamma_h", gamma_h) * (1.0 - _finite("eta_h_gn", eta_h_gn)) + 1.0


def eq_i25_relative_overtemperature_from_needs(q_h_nd_mj: float, q_h_gn_mj: float, q_h_ht_mj: float) -> float:
    """Annex I Eq. (I.25): ``dTR,H`` from need, gains and heat transfer."""
    return (_finite("q_h_nd_mj", q_h_nd_mj) + _finite("q_h_gn_mj", q_h_gn_mj)) / _positive("q_h_ht_mj", q_h_ht_mj)


def eq_i26_overtemperature_from_non_utilized_gains_kh(
    eta_h_gn: float,
    q_h_gn_mj: float,
    h_tr_adj_w_k: float,
    h_ve_adj_w_k: float,
) -> float:
    """Annex I Eq. (I.26): accumulated overtemperature from non-utilized gains."""
    h_total = _positive("h_tr_adj_w_k + h_ve_adj_w_k", _finite("h_tr_adj_w_k", h_tr_adj_w_k) + _finite("h_ve_adj_w_k", h_ve_adj_w_k))
    return (1.0 / 0.0036) * (1.0 - _finite("eta_h_gn", eta_h_gn)) * _finite("q_h_gn_mj", q_h_gn_mj) / h_total


# ---------------------------------------------------------------------------
# Annex I.5: contrast with degree-day method
# ---------------------------------------------------------------------------


def eq_i27_utilization_factor_heating_need_from_accumulated_delta_mj(
    h_tr_adj_w_k: float,
    h_ve_adj_w_k: float,
    accumulated_delta_theta_k_ms: float,
    eta_h_gn: float,
    q_h_gn_mj: float,
) -> float:
    """Annex I Eq. (I.27): utilization-factor heating need using all intervals.

    ``accumulated_delta_theta_k_ms`` is the sum/integral of
    ``theta_int_set,H - theta_e`` over the period in K·Ms. The return value is
    constrained to >= 0, matching the subject-to non-negative condition.
    """
    h_total = _finite("h_tr_adj_w_k", h_tr_adj_w_k) + _finite("h_ve_adj_w_k", h_ve_adj_w_k)
    q = h_total * _finite("accumulated_delta_theta_k_ms", accumulated_delta_theta_k_ms) - _finite("eta_h_gn", eta_h_gn) * _finite("q_h_gn_mj", q_h_gn_mj)
    return max(0.0, q)


def eq_i28_degree_day_heating_need_from_positive_delta_mj(
    h_tr_adj_w_k: float,
    h_ve_adj_w_k: float,
    accumulated_positive_delta_theta_k_ms: float,
) -> float:
    """Annex I Eq. (I.28): degree-day/degree-hour heating approximation.

    ``accumulated_positive_delta_theta_k_ms`` is the positive-only accumulated
    base-temperature difference in K·Ms. The return is in MJ.
    """
    h_total = _finite("h_tr_adj_w_k", h_tr_adj_w_k) + _finite("h_ve_adj_w_k", h_ve_adj_w_k)
    return h_total * _non_negative("accumulated_positive_delta_theta_k_ms", accumulated_positive_delta_theta_k_ms)


def accumulate_delta_theta_k_ms(theta_set_deg_c: float, theta_e_values_deg_c: Sequence[float], duration_each_megaseconds: float) -> float:
    """Helper for Eq. (I.27): sum all set-point minus external-temperature intervals."""
    return sum((_finite("theta_set_deg_c", theta_set_deg_c) - _finite(f"theta_e_values_deg_c[{i}]", theta_e)) * _non_negative("duration_each_megaseconds", duration_each_megaseconds) for i, theta_e in enumerate(theta_e_values_deg_c))


def accumulate_positive_delta_theta_k_ms(theta_base_deg_c: float, theta_e_values_deg_c: Sequence[float], duration_each_megaseconds: float) -> float:
    """Helper for Eq. (I.28): positive-only accumulated degree-day/hour difference."""
    dt = _non_negative("duration_each_megaseconds", duration_each_megaseconds)
    base = _finite("theta_base_deg_c", theta_base_deg_c)
    return sum(max(0.0, base - _finite(f"theta_e_values_deg_c[{i}]", theta_e)) * dt for i, theta_e in enumerate(theta_e_values_deg_c))


def run_annex_i_self_checks() -> dict[str, object]:
    """Run deterministic self-checks for Annex I implementation."""
    q_h_ht = 100.0
    q_h_gn = 40.0
    eta_h = 0.75
    q_h_nd = eq_i1_heating_need_reduced(q_h_ht, eta_h, q_h_gn)
    q_c_gn = 120.0
    q_c_ht = 50.0
    eta_c = 0.6
    q_c_nd = eq_i2_cooling_need_reduced(q_c_gn, eta_c, q_c_ht)
    q_ht_from_coeff = eq_i3_total_heat_transfer_mj(h_tr_adj_w_k=60.0, h_ve_adj_w_k=40.0, theta_int_set_deg_c=20.0, theta_e_deg_c=10.0, duration_megaseconds=2.0)
    q_gn = eq_i4_total_heat_gains(25.0, 15.0)
    q_real = eq_i5_real_heat_transfer_heating_mj(60.0, 40.0, 22.0, 10.0, 2.0)
    q_full_h = eq_i6_heating_need_full(q_real, 40.0)
    bb_ht = eq_i8_black_box_heat_transfer(100.0, 50.0)
    bb_gn = eq_i9_black_box_heat_gains(q_h_nd_2_mj=70.0, q_h_nd_3_mj=95.0, q_c_nd_2_mj=90.0, q_c_nd_3_mj=30.0)
    eta_from_sim_h = eq_i10_gain_utilization_factor_heating_from_simulation(100.0, 70.0, 40.0)
    eta_from_sim_c = eq_i11_loss_utilization_factor_cooling_from_simulation(120.0, 90.0, 50.0)
    ratios = eq_i12_heat_balance_ratios(40.0, 100.0, 120.0, 50.0)
    eta_seas_h = eq_i13_seasonal_gain_utilization_heating([100.0, 80.0], [70.0, 50.0], [40.0, 30.0])
    eta_seas_c = eq_i14_seasonal_loss_utilization_cooling([120.0, 60.0], [90.0, 30.0], [50.0, 40.0])
    heating_limit = eq_i15_heating_season_limit_temperature_deg_c(20.0, 0.8, 2.0, 60.0, 40.0)
    cooling_limit = eq_i16_cooling_season_limit_temperature_deg_c(26.0, 0.8, 2.0, 60.0, 40.0)
    tao = eq_i18_accumulated_overtemperature_kh(22.0, 20.0, 2.0)
    dtr = eq_i19_relative_overtemperature(22.0, 10.0, 20.0)
    q_real_dtr = eq_i20_real_heat_transfer_from_dtr(2000.0, dtr)
    q_extra_tao = eq_i21_extra_heat_transfer_from_overtemperature_mj(60.0, 40.0, tao)
    q_extra_eta = eq_i23_extra_heat_transfer_from_non_utilized_gains_mj(0.75, 40.0)
    dtr_eta = eq_i24_relative_overtemperature_from_eta(0.4, 0.75)
    dtr_needs = eq_i25_relative_overtemperature_from_needs(70.0, 40.0, 100.0)
    tao_eta = eq_i26_overtemperature_from_non_utilized_gains_kh(0.75, 40.0, 60.0, 40.0)
    acc_all = accumulate_delta_theta_k_ms(20.0, [18.0, 22.0, 10.0], 0.0036)
    util_need = eq_i27_utilization_factor_heating_need_from_accumulated_delta_mj(60.0, 40.0, acc_all, 0.75, 1.0)
    acc_pos = accumulate_positive_delta_theta_k_ms(18.0, [16.0, 20.0, 10.0], 0.0036)
    degree_need = eq_i28_degree_day_heating_need_from_positive_delta_mj(60.0, 40.0, acc_pos)

    checks = [
        {"check": "eq_i1_reduced_heating_need", "pass": q_h_nd == 70.0},
        {"check": "eq_i2_reduced_cooling_need", "pass": q_c_nd == 90.0},
        {"check": "eq_i3_total_heat_transfer_two_forms", "pass": q_ht_from_coeff == 2000.0 and eq_i3_total_heat_transfer_mj(12.0, 8.0) == 20.0},
        {"check": "eq_i4_total_heat_gains", "pass": q_gn == 40.0},
        {"check": "eq_i5_i6_i7_full_balances", "pass": q_real == 2400.0 and q_full_h == 2360.0 and eq_i7_cooling_need_full(120.0, 50.0) == 70.0},
        {"check": "eq_i8_black_box_heat_transfer", "pass": bb_ht.q_h_ht_mj == 100.0 and bb_ht.q_c_ht_mj == 50.0},
        {"check": "eq_i9_black_box_heat_gains", "pass": bb_gn.q_h_gn_mj == 25.0 and bb_gn.q_c_gn_mj == 60.0},
        {"check": "eq_i10_i11_utilization_from_simulation", "pass": eta_from_sim_h == 0.75 and eta_from_sim_c == 0.6},
        {"check": "eq_i12_heat_balance_ratios", "pass": ratios.gamma_h == 0.4 and ratios.gamma_c == 2.4},
        {"check": "eq_i13_i14_seasonal_conversion", "pass": abs(eta_seas_h - ((180-120)/70)) < 1e-12 and abs(eta_seas_c - ((180-120)/90)) < 1e-12},
        {"check": "eq_i15_heating_season_condition", "pass": heating_limit < 20.0 and eq_i15_is_heating_season_day(theta_e_day_deg_c=10.0, theta_i_set_h_day_deg_c=20.0, eta_h_gn_1=0.8, q_gn_day_mj=2.0, h_tr_adj_w_k=60.0, h_ve_adj_w_k=40.0)},
        {"check": "eq_i16_cooling_season_condition", "pass": cooling_limit > 26.0 and eq_i16_is_cooling_season_day(theta_e_day_deg_c=30.0, theta_int_set_c_day_deg_c=26.0, eta_c_ls_1=0.8, q_gn_day_mj=2.0, h_tr_adj_w_k=60.0, h_ve_adj_w_k=40.0)},
        {"check": "eq_i18_overtemperature", "pass": abs(tao - 1111.111111111111) < 1e-9},
        {"check": "eq_i19_i20_relative_overtemperature", "pass": dtr == 1.2 and q_real_dtr == 2400.0},
        {"check": "eq_i21_eq_i23_extra_heat_transfer_consistency", "pass": abs(q_extra_tao - 400.0) < 1e-9 and q_extra_eta == 10.0},
        {"check": "eq_i22_real_balance", "pass": eq_i22_heating_need_real_balance(2400.0, 40.0) == 2360.0},
        {"check": "eq_i24_i25_relative_overtemperature", "pass": dtr_eta == 1.1 and dtr_needs == 1.1},
        {"check": "eq_i26_overtemperature_from_non_utilized_gains", "pass": abs(tao_eta - (10.0 / 0.36)) < 1e-12},
        {"check": "eq_i27_utilization_heating_need", "pass": abs(util_need - (100.0 * acc_all - 0.75)) < 1e-12},
        {"check": "eq_i28_degree_day_method", "pass": abs(degree_need - 100.0 * acc_pos) < 1e-12},
    ]
    return {
        "implemented_annex_i_equation_ids": sorted(IMPLEMENTED_ANNEX_I_EQUATION_IDS),
        "implemented_annex_i_equation_count": len(IMPLEMENTED_ANNEX_I_EQUATION_IDS),
        "implemented_annex_i_table_ids": sorted(IMPLEMENTED_ANNEX_I_TABLE_IDS),
        "implemented_annex_i_table_count": len(IMPLEMENTED_ANNEX_I_TABLE_IDS),
        "checks": checks,
        "all_checks_pass": all(c["pass"] for c in checks),
        "sample_values": {
            "q_h_nd_reduced": q_h_nd,
            "q_c_nd_reduced": q_c_nd,
            "q_ht_from_coeff": q_ht_from_coeff,
            "q_real": q_real,
            "black_box_heat_transfer": bb_ht.__dict__,
            "black_box_heat_gains": bb_gn.__dict__,
            "eta_from_sim_h": eta_from_sim_h,
            "eta_from_sim_c": eta_from_sim_c,
            "ratios": ratios.__dict__,
            "heating_limit": heating_limit,
            "cooling_limit": cooling_limit,
            "tao_h_kh": tao,
            "dtr_h": dtr,
            "degree_need": degree_need,
        },
    }


IMPLEMENTED_ANNEX_I_EQUATION_IDS = {f"EQ_I_{i}" for i in range(1, 29)}
