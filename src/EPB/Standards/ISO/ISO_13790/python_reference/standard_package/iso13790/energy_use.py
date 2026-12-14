"""ISO 13790:2008 Clause 14 energy use for space heating and cooling.

This module implements the equation-level content of Clause 14 in an
explicit, audit-friendly form.

Implemented source references
-----------------------------
- Clause 14.1, Eq. (73): annual energy needs for heating and cooling,
  per building zone, from period sums.
- Clause 14.2, Eq. (74): annual energy needs for heating and cooling,
  per combination/cluster of heating, cooling and ventilation systems,
  from zone sums.
- Clause 14.3.1, Eq. (75): system energy use from energy need and an
  overall system efficiency.
- Clause 14.3.3, Eq. (76): annual energy use for central pre-heating of
  the ventilation supply air.
- Clause 14.3.3, Eq. (77): annual energy use for central pre-cooling of
  the ventilation supply air.
- Clause 14.3.5, Eq. (78): split of heating need between preferential and
  non-preferential heating appliances.
- Clause 14.3.4, Table 14: accounting rows and example energy-carrier
  columns for reporting per system combination/cluster or whole building.

Notes
-----
Clause 14 deliberately interfaces to external heating, cooling and ventilation
system standards through Annex A. Functions in this module therefore implement
only the arithmetic explicitly present in ISO 13790 Clause 14 and keep system
losses, auxiliary energy, efficiencies and seasonal fractions as explicit inputs.
"""
from __future__ import annotations

from dataclasses import dataclass, field
from math import isfinite
from typing import Iterable, Literal, Mapping, Sequence

EnergyUseMode = Literal["heating", "cooling"]
EnergyCarrier = str


class ISO13790EnergyUseValueError(ValueError):
    """Raised when a Clause 14 energy-use input is outside its valid domain."""


def _finite(name: str, value: float) -> float:
    value = float(value)
    if not isfinite(value):
        raise ISO13790EnergyUseValueError(f"{name} must be finite, got {value!r}")
    return value


def _non_negative(name: str, value: float) -> float:
    value = _finite(name, value)
    if value < 0.0:
        raise ISO13790EnergyUseValueError(f"{name} must be >= 0, got {value!r}")
    return value


def _positive(name: str, value: float) -> float:
    value = _finite(name, value)
    if value <= 0.0:
        raise ISO13790EnergyUseValueError(f"{name} must be > 0, got {value!r}")
    return value


def _fraction(name: str, value: float) -> float:
    value = _finite(name, value)
    if not 0.0 <= value <= 1.0:
        raise ISO13790EnergyUseValueError(f"{name} must be in [0, 1], got {value!r}")
    return value


def _sum_non_negative(name: str, values: Iterable[float]) -> float:
    total = 0.0
    seen = False
    for i, value in enumerate(values):
        seen = True
        total += _non_negative(f"{name}[{i}]", value)
    if not seen:
        raise ISO13790EnergyUseValueError(f"{name} must contain at least one value")
    return total


def _weighted_monthly_sum(
    *,
    values_mj: Sequence[float],
    fractions: Sequence[float],
    efficiency: float,
    value_name: str,
    fraction_name: str,
    efficiency_name: str,
) -> float:
    if len(values_mj) != len(fractions) or not values_mj:
        raise ISO13790EnergyUseValueError("values_mj and fractions must have equal non-zero length")
    eta = _positive(efficiency_name, efficiency)
    total = 0.0
    for i, (value, fraction) in enumerate(zip(values_mj, fractions)):
        q = _non_negative(f"{value_name}[{i}]", value)
        f = _fraction(f"{fraction_name}[{i}]", fraction)
        total += f * q / eta
    return total


@dataclass(frozen=True)
class EnergyCarrierAmount:
    """Energy amount for one energy carrier.

    Units:
    - amount_mj: MJ
    """

    carrier: EnergyCarrier
    amount_mj: float

    def checked_amount_mj(self) -> float:
        if not self.carrier:
            raise ISO13790EnergyUseValueError("carrier must be a non-empty string")
        return _non_negative("amount_mj", self.amount_mj)


@dataclass(frozen=True)
class SystemUseOptionB:
    """Clause 14.3.1 option b representation.

    This is not numbered as a separate ISO equation, but it is the explicit
    accounting route described in 14.3.1: system energy use as the sum of
    energy need, system thermal loss and auxiliary energy per carrier.
    """

    energy_need_mj: float
    system_loss_mj: float = 0.0
    auxiliary_energy_mj: float = 0.0

    def total_system_energy_use_mj(self) -> float:
        return (
            _non_negative("energy_need_mj", self.energy_need_mj)
            + _non_negative("system_loss_mj", self.system_loss_mj)
            + _non_negative("auxiliary_energy_mj", self.auxiliary_energy_mj)
        )


TABLE_14_ACCOUNTING_ENERGY_USES: Mapping[str, object] = {
    "source": "ISO 13790:2008 Clause 14.3.4 Table 14",
    "caption": "Accounting energy uses, per combination of systems or whole building",
    "energy_carrier_columns_examples": (
        "heat",
        "oil",
        "gas",
        "coal",
        "district_heating",
        "district_cooling",
        "wood",
        "electricity",
        "carrier_n",
    ),
    "use_of_energy_rows": (
        "energy_needs_for_heating",
        "energy_need_for_central_pre_heating_of_ventilation_air",
        "heating_system_thermal_losses",
        "heating_system_energy_use",
        "auxiliary_energy_use_for_heating",
        "energy_needs_for_cooling",
        "energy_need_for_central_pre_cooling_of_ventilation_air",
        "cooling_system_thermal_losses",
        "cooling_system_energy_use",
        "auxiliary_energy_use_for_cooling",
        "energy_use_for_ventilation_fans_and_controls",
        "ventilation_system_thermal_losses_for_central_pre_heating",
        "ventilation_system_thermal_losses_for_central_pre_cooling",
        "energy_use_for_central_pre_heating_of_ventilation_air",
        "energy_use_for_central_pre_cooling_of_ventilation_air",
        "sub_total",
        "total",
    ),
    "blank_cells_mean": "input_possible_or_required",
    "grey_cells_mean": "not_applicable",
    "completion_scope": "per_cluster_of_zones_with_same_system_combination_or_whole_building",
}


@dataclass
class EnergyAccountingTable14:
    """Sparse accounting table following the structure of Table 14.

    The standard states that rows and carrier columns must be adapted to the
    building concerned. This class provides a traceable sparse representation
    that can be filled for one cluster of zones or for the whole building.
    """

    result_scope: str
    carrier_columns: tuple[EnergyCarrier, ...] = tuple(TABLE_14_ACCOUNTING_ENERGY_USES["energy_carrier_columns_examples"])  # type: ignore[arg-type]
    rows: tuple[str, ...] = tuple(TABLE_14_ACCOUNTING_ENERGY_USES["use_of_energy_rows"])  # type: ignore[arg-type]
    values_mj: dict[tuple[str, EnergyCarrier], float] = field(default_factory=dict)

    def set_value(self, row: str, carrier: EnergyCarrier, value_mj: float) -> None:
        if row not in self.rows:
            raise ISO13790EnergyUseValueError(f"unknown Table 14 row: {row!r}")
        if carrier not in self.carrier_columns:
            raise ISO13790EnergyUseValueError(f"unknown Table 14 carrier: {carrier!r}")
        self.values_mj[(row, carrier)] = _non_negative("value_mj", value_mj)

    def get_value(self, row: str, carrier: EnergyCarrier, default: float = 0.0) -> float:
        if row not in self.rows:
            raise ISO13790EnergyUseValueError(f"unknown Table 14 row: {row!r}")
        if carrier not in self.carrier_columns:
            raise ISO13790EnergyUseValueError(f"unknown Table 14 carrier: {carrier!r}")
        return self.values_mj.get((row, carrier), _non_negative("default", default))

    def row_total_mj(self, row: str) -> float:
        if row not in self.rows:
            raise ISO13790EnergyUseValueError(f"unknown Table 14 row: {row!r}")
        return sum(self.values_mj.get((row, carrier), 0.0) for carrier in self.carrier_columns)

    def carrier_total_mj(self, carrier: EnergyCarrier) -> float:
        if carrier not in self.carrier_columns:
            raise ISO13790EnergyUseValueError(f"unknown Table 14 carrier: {carrier!r}")
        return sum(self.values_mj.get((row, carrier), 0.0) for row in self.rows)

    def grand_total_mj(self) -> float:
        return sum(self.values_mj.values())


def eq_73_annual_heating_need_per_zone_mj(q_h_nd_steps_mj: Sequence[float]) -> float:
    """ISO 13790:2008 Eq. (73), Clause 14.1.

    Annual energy need for heating for a building zone, by summing the heating
    energy need over calculation steps. Values are in MJ.
    """

    return _sum_non_negative("q_h_nd_steps_mj", q_h_nd_steps_mj)


def eq_73_annual_cooling_need_per_zone_mj(q_c_nd_steps_mj: Sequence[float]) -> float:
    """ISO 13790:2008 Eq. (73), Clause 14.1.

    Annual energy need for cooling for a building zone, by summing the cooling
    energy need over calculation steps. Values are in MJ.
    """

    return _sum_non_negative("q_c_nd_steps_mj", q_c_nd_steps_mj)


def eq_74_annual_heating_need_per_system_combination_mj(q_h_nd_an_zones_mj: Sequence[float]) -> float:
    """ISO 13790:2008 Eq. (74), Clause 14.2.

    Annual heating need for one combination/cluster of heating, cooling and
    ventilation systems, by summing annual zone needs. Values are in MJ.
    """

    return _sum_non_negative("q_h_nd_an_zones_mj", q_h_nd_an_zones_mj)


def eq_74_annual_cooling_need_per_system_combination_mj(q_c_nd_an_zones_mj: Sequence[float]) -> float:
    """ISO 13790:2008 Eq. (74), Clause 14.2.

    Annual cooling need for one combination/cluster of heating, cooling and
    ventilation systems, by summing annual zone needs. Values are in MJ.
    """

    return _sum_non_negative("q_c_nd_an_zones_mj", q_c_nd_an_zones_mj)


def eq_75_system_energy_use_mj(energy_need_mj: float, overall_system_efficiency: float) -> float:
    """ISO 13790:2008 Eq. (75), Clause 14.3.1.

    Q_sys = Q_nd / eta_sys

    Applies to heating or cooling when system heat losses are represented via
    an overall system efficiency. Auxiliary energy must be added separately if
    it is not included in the efficiency definition.
    """

    q_nd = _non_negative("energy_need_mj", energy_need_mj)
    eta = _positive("overall_system_efficiency", overall_system_efficiency)
    return q_nd / eta


def eq_75_heating_system_energy_use_mj(q_h_nd_mj: float, eta_h_sys: float) -> float:
    """Heating wrapper for ISO 13790:2008 Eq. (75)."""

    return eq_75_system_energy_use_mj(q_h_nd_mj, eta_h_sys)


def eq_75_cooling_system_energy_use_mj(q_c_nd_mj: float, eta_c_sys: float) -> float:
    """Cooling wrapper for ISO 13790:2008 Eq. (75)."""

    return eq_75_system_energy_use_mj(q_c_nd_mj, eta_c_sys)


def eq_76_annual_energy_use_central_pre_heating_mj(
    q_v_nd_pre_heat_monthly_mj: Sequence[float],
    heating_season_fractions: Sequence[float],
    eta_v_sys_pre_heat: float,
) -> float:
    """ISO 13790:2008 Eq. (76), Clause 14.3.3.

    Q_V,sys,pre-heat,an = sum_m(f_H,m * Q_V,nd,pre-heat,m / eta_V,sys,pre-heat)
    """

    return _weighted_monthly_sum(
        values_mj=q_v_nd_pre_heat_monthly_mj,
        fractions=heating_season_fractions,
        efficiency=eta_v_sys_pre_heat,
        value_name="q_v_nd_pre_heat_monthly_mj",
        fraction_name="heating_season_fractions",
        efficiency_name="eta_v_sys_pre_heat",
    )


def eq_77_annual_energy_use_central_pre_cooling_mj(
    q_v_nd_pre_cool_monthly_mj: Sequence[float],
    cooling_season_fractions: Sequence[float],
    eta_v_sys_pre_cool: float,
) -> float:
    """ISO 13790:2008 Eq. (77), Clause 14.3.3.

    Q_V,sys,pre-cool,an = sum_m(f_C,m * Q_V,nd,pre-cool,m / eta_V,sys,pre-cool)
    """

    return _weighted_monthly_sum(
        values_mj=q_v_nd_pre_cool_monthly_mj,
        fractions=cooling_season_fractions,
        efficiency=eta_v_sys_pre_cool,
        value_name="q_v_nd_pre_cool_monthly_mj",
        fraction_name="cooling_season_fractions",
        efficiency_name="eta_v_sys_pre_cool",
    )


def seasonal_energy_use_from_fixed_to_actual_season_mj(
    q_nd_fixed_season_mj: float,
    actual_season_length: float,
    fixed_season_length: float,
    efficiency: float = 1.0,
) -> float:
    """Seasonal-method helper mentioned below Eq. (76)--(77).

    For the seasonal method, ISO 13790 replaces the monthly sum by the ratio of
    actual season length and fixed season length. The unit of both lengths is
    arbitrary but must be the same.
    """

    q = _non_negative("q_nd_fixed_season_mj", q_nd_fixed_season_mj)
    actual = _non_negative("actual_season_length", actual_season_length)
    fixed = _positive("fixed_season_length", fixed_season_length)
    eta = _positive("efficiency", efficiency)
    return q * actual / fixed / eta


def auxiliary_energy_use_with_operation_period_mj(
    monthly_auxiliary_energy_mj: Sequence[float],
    operation_fractions: Sequence[float],
) -> float:
    """Apply operation-period fractions to season-dependent auxiliary energy.

    Clause 14.3.1 and 14.3.3 allow/require season-length-dependent provisions
    to be multiplied by heating or cooling season fractions. This helper is not
    a numbered equation but keeps that accounting rule explicit.
    """

    if len(monthly_auxiliary_energy_mj) != len(operation_fractions) or not monthly_auxiliary_energy_mj:
        raise ISO13790EnergyUseValueError("monthly_auxiliary_energy_mj and operation_fractions must have equal non-zero length")
    total = 0.0
    for i, (aux, fraction) in enumerate(zip(monthly_auxiliary_energy_mj, operation_fractions)):
        total += _non_negative(f"monthly_auxiliary_energy_mj[{i}]", aux) * _fraction(f"operation_fractions[{i}]", fraction)
    return total


def option_a_system_thermal_loss_mj(system_energy_use_mj: float, energy_need_mj: float) -> float:
    """Clause 14.3.1 option a helper: infer thermal losses by difference.

    The standard describes option a as direct total system energy use, with
    thermal losses obtained as the difference between system energy use and
    energy need. In a real multi-carrier case this can be ambiguous; this
    helper is intended for single-carrier or already allocated values.
    """

    q_sys = _non_negative("system_energy_use_mj", system_energy_use_mj)
    q_nd = _non_negative("energy_need_mj", energy_need_mj)
    return q_sys - q_nd


def option_b_system_energy_use_mj(energy_need_mj: float, system_loss_mj: float = 0.0, auxiliary_energy_mj: float = 0.0) -> float:
    """Clause 14.3.1 option b helper.

    Q_sys,total = Q_nd + Q_sys,ls + Q_sys,aux
    """

    return SystemUseOptionB(energy_need_mj, system_loss_mj, auxiliary_energy_mj).total_system_energy_use_mj()


def eq_78_split_heating_need_preferential_mj(q_h_nd_mj: float, f_pref: float) -> tuple[float, float]:
    """ISO 13790:2008 Eq. (78), Clause 14.3.5.

    Split heating energy need into the part supplied by preferentially operated
    heating appliance(s) and by non-preferential heating appliance(s):

    Q_H,nd,pref = f_pref * Q_H,nd
    Q_H,nd,npref = (1 - f_pref) * Q_H,nd
    """

    q = _non_negative("q_h_nd_mj", q_h_nd_mj)
    f = _fraction("f_pref", f_pref)
    return f * q, (1.0 - f) * q


def merge_table14_accounting_tables(result_scope: str, tables: Sequence[EnergyAccountingTable14]) -> EnergyAccountingTable14:
    """Sum Table 14-style accounting tables for the whole building.

    Clause 14.3.4 states that cluster tables may be summated to obtain the
    values for the whole building. This helper requires identical row and carrier
    structures.
    """

    if not tables:
        raise ISO13790EnergyUseValueError("tables must contain at least one table")
    first = tables[0]
    merged = EnergyAccountingTable14(result_scope=result_scope, carrier_columns=first.carrier_columns, rows=first.rows)
    for table in tables:
        if table.carrier_columns != first.carrier_columns or table.rows != first.rows:
            raise ISO13790EnergyUseValueError("all tables must have identical carrier columns and rows")
        for key, value in table.values_mj.items():
            merged.values_mj[key] = merged.values_mj.get(key, 0.0) + _non_negative("table value", value)
    return merged


IMPLEMENTED_CLAUSE_14_EQUATION_IDS = {"EQ_73", "EQ_74", "EQ_75", "EQ_76", "EQ_77", "EQ_78"}
IMPLEMENTED_CLAUSE_14_TABLE_IDS = {"TBL_14"}


def run_clause_14_self_checks() -> dict[str, object]:
    """Run deterministic checks for Clause 14 implementation."""

    q_h_zone = eq_73_annual_heating_need_per_zone_mj([10.0, 20.0, 0.0])
    q_c_zone = eq_73_annual_cooling_need_per_zone_mj([5.0, 15.0])
    q_h_cluster = eq_74_annual_heating_need_per_system_combination_mj([q_h_zone, 40.0])
    q_c_cluster = eq_74_annual_cooling_need_per_system_combination_mj([q_c_zone, 30.0])
    q_h_sys = eq_75_heating_system_energy_use_mj(q_h_cluster, 0.8)
    q_c_sys = eq_75_cooling_system_energy_use_mj(q_c_cluster, 2.5)
    q_pre_heat = eq_76_annual_energy_use_central_pre_heating_mj([100.0, 100.0, 100.0], [1.0, 0.5, 0.0], 0.75)
    q_pre_cool = eq_77_annual_energy_use_central_pre_cooling_mj([90.0, 90.0], [0.25, 1.0], 3.0)
    pref, npref = eq_78_split_heating_need_preferential_mj(1000.0, 0.65)
    aux = auxiliary_energy_use_with_operation_period_mj([10.0, 20.0, 30.0], [0.0, 0.5, 1.0])
    opt_b = option_b_system_energy_use_mj(100.0, 25.0, 5.0)
    loss = option_a_system_thermal_loss_mj(130.0, 100.0)
    seasonal = seasonal_energy_use_from_fixed_to_actual_season_mj(1000.0, 180.0, 240.0, 0.75)

    table_a = EnergyAccountingTable14(result_scope="zone_cluster_A")
    table_a.set_value("energy_needs_for_heating", "gas", 100.0)
    table_a.set_value("heating_system_energy_use", "gas", 125.0)
    table_b = EnergyAccountingTable14(result_scope="zone_cluster_B")
    table_b.set_value("energy_needs_for_heating", "gas", 50.0)
    table_b.set_value("heating_system_energy_use", "gas", 62.5)
    merged = merge_table14_accounting_tables("whole_building", [table_a, table_b])

    checks = [
        {"check": "eq_73_zone_annual_sums", "pass": q_h_zone == 30.0 and q_c_zone == 20.0},
        {"check": "eq_74_cluster_sums", "pass": q_h_cluster == 70.0 and q_c_cluster == 50.0},
        {"check": "eq_75_system_efficiency", "pass": q_h_sys == 87.5 and q_c_sys == 20.0},
        {"check": "eq_76_pre_heating", "pass": abs(q_pre_heat - 200.0) < 1e-12},
        {"check": "eq_77_pre_cooling", "pass": abs(q_pre_cool - 37.5) < 1e-12},
        {"check": "eq_78_preferential_split", "pass": pref == 650.0 and npref == 350.0},
        {"check": "operation_period_auxiliary_energy", "pass": aux == 40.0},
        {"check": "option_b_system_energy_use", "pass": opt_b == 130.0},
        {"check": "option_a_thermal_loss_difference", "pass": loss == 30.0},
        {"check": "seasonal_fixed_to_actual_ratio", "pass": abs(seasonal - 1000.0) < 1e-12},
        {"check": "table_14_rows_and_carriers", "pass": "energy_use_for_ventilation_fans_and_controls" in TABLE_14_ACCOUNTING_ENERGY_USES["use_of_energy_rows"] and "electricity" in TABLE_14_ACCOUNTING_ENERGY_USES["energy_carrier_columns_examples"]},
        {"check": "table_14_merge_clusters", "pass": merged.get_value("energy_needs_for_heating", "gas") == 150.0 and merged.get_value("heating_system_energy_use", "gas") == 187.5},
    ]
    return {
        "implemented_clause_14_equation_ids": sorted(IMPLEMENTED_CLAUSE_14_EQUATION_IDS),
        "implemented_clause_14_equation_count": len(IMPLEMENTED_CLAUSE_14_EQUATION_IDS),
        "implemented_clause_14_table_ids": sorted(IMPLEMENTED_CLAUSE_14_TABLE_IDS),
        "implemented_clause_14_table_count": len(IMPLEMENTED_CLAUSE_14_TABLE_IDS),
        "checks": checks,
        "all_checks_pass": all(c["pass"] for c in checks),
        "sample_values": {
            "q_h_zone_mj": q_h_zone,
            "q_c_zone_mj": q_c_zone,
            "q_h_cluster_mj": q_h_cluster,
            "q_c_cluster_mj": q_c_cluster,
            "q_h_sys_mj": q_h_sys,
            "q_c_sys_mj": q_c_sys,
            "q_pre_heat_mj": q_pre_heat,
            "q_pre_cool_mj": q_pre_cool,
            "preferential_split_mj": {"preferred": pref, "non_preferred": npref},
            "auxiliary_operation_period_mj": aux,
            "option_b_total_mj": opt_b,
            "option_a_loss_mj": loss,
            "seasonal_ratio_energy_use_mj": seasonal,
            "merged_table14_values_mj": {f"{row}|{carrier}": value for (row, carrier), value in merged.values_mj.items()},
        },
    }
