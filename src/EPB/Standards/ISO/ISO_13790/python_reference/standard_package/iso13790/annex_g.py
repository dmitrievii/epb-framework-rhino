"""ISO 13790:2008 Annex G simplified methods and standard input data.

Implemented source references
-----------------------------
- Annex G Eq. (G.1)--(G.7): informative simplified equations.
- Annex G Tables G.1--G.12: informative default values and example tables.

Audit notes
-----------
Annex G is informative. The data and helpers in this module are therefore
implemented as auditable defaults and simplified methods to be used when no
national values are available. They must not silently override national annexes,
national building codes, or project-specific inputs.
"""
from __future__ import annotations

from dataclasses import dataclass
from math import isfinite, radians, tan, isclose
from typing import Any, Literal, Mapping, Sequence


class AnnexGValueError(ValueError):
    """Raised when Annex G simplified-method input data are invalid."""


IMPLEMENTED_ANNEX_G_EQUATION_IDS: set[str] = {
    "EQ_G_1", "EQ_G_2", "EQ_G_3", "EQ_G_4", "EQ_G_5", "EQ_G_6", "EQ_G_7",
}
IMPLEMENTED_ANNEX_G_TABLE_IDS: set[str] = {
    "TBL_G_1", "TBL_G_2", "TBL_G_3", "TBL_G_4", "TBL_G_5", "TBL_G_6",
    "TBL_G_7", "TBL_G_8", "TBL_G_9", "TBL_G_10", "TBL_G_11", "TBL_G_12",
}

Orientation = Literal["N", "E", "S", "W", "E/W"]
CurtainPosition = Literal["inside", "outside"]


@dataclass(frozen=True)
class ThermalBridgeSurchargeRule:
    """Table G.1 default surcharge rule for opaque construction U-values."""

    lower_inclusive_w_m2k: float | None
    upper_exclusive_w_m2k: float | None
    delta_u_tb_w_m2k: float


@dataclass(frozen=True)
class CurtainReductionFactor:
    """Table G.3 curtain reduction-factor row."""

    curtain_type: str
    absorption: float
    transmission: float
    reduction_inside: float
    reduction_outside: float


@dataclass(frozen=True)
class ResidentialGainScheduleRow:
    """Table G.8 heat-flow schedule row for residential buildings."""

    day_group: str
    hours: str
    living_room_plus_kitchen_w_m2: float
    other_conditioned_areas_w_m2: float


@dataclass(frozen=True)
class OfficeGainScheduleRow:
    """Table G.9 heat-flow schedule row for offices."""

    day_group: str
    hours: str
    office_spaces_w_m2: float
    other_rooms_lobbies_corridors_w_m2: float


@dataclass(frozen=True)
class OccupancyDensityClass:
    """Table G.10 non-residential occupant heat-flow defaults."""

    class_id: str
    conditioned_floor_area_per_person_m2: float
    simultaneity: float
    occupant_heat_flow_w_m2: float


@dataclass(frozen=True)
class ApplianceGainDefault:
    """Table G.11 non-residential appliance heat-flow defaults."""

    building_use: str
    heat_production_during_operation_w_m2: float
    fraction_of_time_present: float
    average_heat_flow_w_m2: float


@dataclass(frozen=True)
class ConventionalOccupancyInput:
    """Table G.12 conventional input row for one building category."""

    building_category: str
    winter_setpoint_deg_c: float
    summer_setpoint_deg_c: float
    area_per_person_m2_per_person: float
    average_heat_flow_per_person_w: float
    metabolic_gain_w_m2: float
    presence_time_h_per_day: float
    annual_electricity_use_kwh_m2: float
    fraction_electricity_inside_conditioned_part: float
    airflow_external_m3_h_m2: float
    airflow_external_m3_h_person: float
    dhw_heating_need_kwh_m2: float


# Table G.1. The first row is rendered as "Uop,mn >= 0.8" in the source.
TABLE_G_1_THERMAL_BRIDGE_SURCHARGE: tuple[ThermalBridgeSurchargeRule, ...] = (
    ThermalBridgeSurchargeRule(lower_inclusive_w_m2k=0.8, upper_exclusive_w_m2k=None, delta_u_tb_w_m2k=0.0),
    ThermalBridgeSurchargeRule(lower_inclusive_w_m2k=0.4, upper_exclusive_w_m2k=0.8, delta_u_tb_w_m2k=0.05),
    ThermalBridgeSurchargeRule(lower_inclusive_w_m2k=None, upper_exclusive_w_m2k=0.4, delta_u_tb_w_m2k=0.10),
)

# Table G.2.
TABLE_G_2_GLAZING_GN: dict[str, float] = {
    "single_glazing": 0.85,
    "double_glazing": 0.75,
    "double_glazing_selective_low_e": 0.67,
    "triple_glazing": 0.70,
    "triple_glazing_two_selective_low_e": 0.50,
    "double_window": 0.75,
}

# Table G.3.
TABLE_G_3_CURTAIN_REDUCTION_FACTORS: tuple[CurtainReductionFactor, ...] = (
    CurtainReductionFactor("white_venetian_blinds", 0.10, 0.05, 0.25, 0.10),
    CurtainReductionFactor("white_venetian_blinds", 0.10, 0.10, 0.30, 0.15),
    CurtainReductionFactor("white_venetian_blinds", 0.10, 0.30, 0.45, 0.35),
    CurtainReductionFactor("white_venetian_blinds", 0.10, 0.50, 0.65, 0.55),
    CurtainReductionFactor("white_curtains", 0.10, 0.70, 0.80, 0.75),
    CurtainReductionFactor("white_curtains", 0.10, 0.90, 0.95, 0.95),
    CurtainReductionFactor("coloured_textiles", 0.30, 0.10, 0.42, 0.17),
    CurtainReductionFactor("coloured_textiles", 0.30, 0.30, 0.57, 0.37),
    CurtainReductionFactor("coloured_textiles", 0.30, 0.50, 0.77, 0.57),
    CurtainReductionFactor("aluminium_coated_textiles", 0.20, 0.05, 0.20, 0.08),
)

# Table G.4. Nested as city -> month 1..12 or "annual" -> orientation.
TABLE_G_4_MOVABLE_SHADING_FWITH: dict[str, dict[int | str, dict[str, float]]] = {
    "paris": {
        1: {"N": 0.00, "E": 0.15, "S": 0.58, "W": 0.09},
        2: {"N": 0.00, "E": 0.19, "S": 0.52, "W": 0.13},
        3: {"N": 0.00, "E": 0.53, "S": 0.76, "W": 0.44},
        4: {"N": 0.00, "E": 0.32, "S": 0.50, "W": 0.26},
        5: {"N": 0.00, "E": 0.31, "S": 0.44, "W": 0.27},
        6: {"N": 0.00, "E": 0.42, "S": 0.47, "W": 0.38},
        7: {"N": 0.00, "E": 0.51, "S": 0.59, "W": 0.40},
        8: {"N": 0.00, "E": 0.37, "S": 0.54, "W": 0.31},
        9: {"N": 0.00, "E": 0.28, "S": 0.52, "W": 0.20},
        10: {"N": 0.00, "E": 0.13, "S": 0.53, "W": 0.16},
        11: {"N": 0.00, "E": 0.08, "S": 0.47, "W": 0.09},
        12: {"N": 0.00, "E": 0.07, "S": 0.46, "W": 0.08},
        "annual": {"N": 0.00, "E": 0.36, "S": 0.55, "W": 0.30},
    },
    "rome": {
        1: {"N": 0.00, "E": 0.52, "S": 0.81, "W": 0.39},
        2: {"N": 0.00, "E": 0.48, "S": 0.82, "W": 0.55},
        3: {"N": 0.00, "E": 0.66, "S": 0.81, "W": 0.63},
        4: {"N": 0.00, "E": 0.71, "S": 0.74, "W": 0.62},
        5: {"N": 0.00, "E": 0.71, "S": 0.62, "W": 0.64},
        6: {"N": 0.00, "E": 0.75, "S": 0.56, "W": 0.68},
        7: {"N": 0.00, "E": 0.74, "S": 0.62, "W": 0.73},
        8: {"N": 0.00, "E": 0.75, "S": 0.76, "W": 0.72},
        9: {"N": 0.00, "E": 0.73, "S": 0.82, "W": 0.67},
        10: {"N": 0.00, "E": 0.72, "S": 0.86, "W": 0.60},
        11: {"N": 0.00, "E": 0.62, "S": 0.84, "W": 0.30},
        12: {"N": 0.00, "E": 0.50, "S": 0.86, "W": 0.42},
        "annual": {"N": 0.00, "E": 0.69, "S": 0.77, "W": 0.63},
    },
    "stockholm": {
        1: {"N": 0.00, "E": 0.10, "S": 0.71, "W": 0.00},
        2: {"N": 0.00, "E": 0.42, "S": 0.76, "W": 0.18},
        3: {"N": 0.00, "E": 0.56, "S": 0.77, "W": 0.47},
        4: {"N": 0.00, "E": 0.74, "S": 0.80, "W": 0.59},
        5: {"N": 0.02, "E": 0.70, "S": 0.71, "W": 0.59},
        6: {"N": 0.05, "E": 0.69, "S": 0.66, "W": 0.56},
        7: {"N": 0.03, "E": 0.67, "S": 0.65, "W": 0.53},
        8: {"N": 0.00, "E": 0.61, "S": 0.70, "W": 0.54},
        9: {"N": 0.00, "E": 0.58, "S": 0.70, "W": 0.44},
        10: {"N": 0.00, "E": 0.47, "S": 0.74, "W": 0.24},
        11: {"N": 0.00, "E": 0.19, "S": 0.62, "W": 0.00},
        12: {"N": 0.00, "E": 0.00, "S": 0.59, "W": 0.00},
        "annual": {"N": 0.02, "E": 0.62, "S": 0.71, "W": 0.50},
    },
}

# Tables G.5--G.7. Nested as latitude -> parameter angle -> orientation group.
TABLE_G_5_HORIZON_FHOR: dict[int, dict[int, dict[str, float]]] = {
    45: {0: {"S": 1.00, "E/W": 1.00, "N": 1.00}, 10: {"S": 0.97, "E/W": 0.95, "N": 1.00}, 20: {"S": 0.85, "E/W": 0.82, "N": 0.98}, 30: {"S": 0.62, "E/W": 0.70, "N": 0.94}, 40: {"S": 0.46, "E/W": 0.61, "N": 0.90}},
    55: {0: {"S": 1.00, "E/W": 1.00, "N": 1.00}, 10: {"S": 0.94, "E/W": 0.92, "N": 0.99}, 20: {"S": 0.68, "E/W": 0.75, "N": 0.95}, 30: {"S": 0.49, "E/W": 0.62, "N": 0.92}, 40: {"S": 0.40, "E/W": 0.56, "N": 0.89}},
    65: {0: {"S": 1.00, "E/W": 1.00, "N": 1.00}, 10: {"S": 0.86, "E/W": 0.89, "N": 0.97}, 20: {"S": 0.58, "E/W": 0.68, "N": 0.93}, 30: {"S": 0.41, "E/W": 0.54, "N": 0.89}, 40: {"S": 0.29, "E/W": 0.49, "N": 0.85}},
}

TABLE_G_6_OVERHANG_FOV: dict[int, dict[int, dict[str, float]]] = {
    45: {0: {"S": 1.00, "E/W": 1.00, "N": 1.00}, 30: {"S": 0.90, "E/W": 0.89, "N": 0.91}, 45: {"S": 0.74, "E/W": 0.76, "N": 0.80}, 60: {"S": 0.50, "E/W": 0.58, "N": 0.66}},
    55: {0: {"S": 1.00, "E/W": 1.00, "N": 1.00}, 30: {"S": 0.93, "E/W": 0.91, "N": 0.91}, 45: {"S": 0.80, "E/W": 0.79, "N": 0.80}, 60: {"S": 0.60, "E/W": 0.61, "N": 0.65}},
    65: {0: {"S": 1.00, "E/W": 1.00, "N": 1.00}, 30: {"S": 0.95, "E/W": 0.92, "N": 0.90}, 45: {"S": 0.85, "E/W": 0.81, "N": 0.80}, 60: {"S": 0.66, "E/W": 0.65, "N": 0.66}},
}

TABLE_G_7_FINS_FFIN: dict[int, dict[int, dict[str, float]]] = {
    45: {0: {"S": 1.00, "E/W": 1.00, "N": 1.00}, 30: {"S": 0.94, "E/W": 0.92, "N": 1.00}, 45: {"S": 0.84, "E/W": 0.84, "N": 1.00}, 60: {"S": 0.72, "E/W": 0.75, "N": 1.00}},
    55: {0: {"S": 1.00, "E/W": 1.00, "N": 1.00}, 30: {"S": 0.94, "E/W": 0.91, "N": 0.99}, 45: {"S": 0.86, "E/W": 0.83, "N": 0.99}, 60: {"S": 0.74, "E/W": 0.75, "N": 0.99}},
    65: {0: {"S": 1.00, "E/W": 1.00, "N": 1.00}, 30: {"S": 0.94, "E/W": 0.90, "N": 0.98}, 45: {"S": 0.85, "E/W": 0.82, "N": 0.98}, 60: {"S": 0.73, "E/W": 0.73, "N": 0.98}},
}

TABLE_G_8_RESIDENTIAL_GAINS: tuple[ResidentialGainScheduleRow, ...] = (
    ResidentialGainScheduleRow("monday_to_friday", "07:00-17:00", 8.0, 1.0),
    ResidentialGainScheduleRow("monday_to_friday", "17:00-23:00", 20.0, 1.0),
    ResidentialGainScheduleRow("monday_to_friday", "23:00-07:00", 2.0, 6.0),
    ResidentialGainScheduleRow("monday_to_friday", "average", 9.0, 2.67),
    ResidentialGainScheduleRow("saturday_and_sunday", "07:00-17:00", 8.0, 2.0),
    ResidentialGainScheduleRow("saturday_and_sunday", "17:00-23:00", 20.0, 4.0),
    ResidentialGainScheduleRow("saturday_and_sunday", "23:00-07:00", 2.0, 6.0),
    ResidentialGainScheduleRow("saturday_and_sunday", "average", 9.0, 3.83),
    ResidentialGainScheduleRow("average", "average", 9.0, 3.0),
)

TABLE_G_9_OFFICE_GAINS: tuple[OfficeGainScheduleRow, ...] = (
    OfficeGainScheduleRow("monday_to_friday", "07:00-17:00", 20.0, 8.0),
    OfficeGainScheduleRow("monday_to_friday", "17:00-23:00", 2.0, 1.0),
    OfficeGainScheduleRow("monday_to_friday", "23:00-07:00", 2.0, 1.0),
    OfficeGainScheduleRow("monday_to_friday", "average", 9.50, 3.92),
    OfficeGainScheduleRow("saturday_and_sunday", "07:00-17:00", 2.0, 1.0),
    OfficeGainScheduleRow("saturday_and_sunday", "17:00-23:00", 2.0, 1.0),
    OfficeGainScheduleRow("saturday_and_sunday", "23:00-07:00", 2.0, 1.0),
    OfficeGainScheduleRow("saturday_and_sunday", "average", 2.0, 1.0),
    OfficeGainScheduleRow("average", "average", 7.4, 3.1),
)

TABLE_G_10_OCCUPANT_HEAT_FLOW: dict[str, OccupancyDensityClass] = {
    "I": OccupancyDensityClass("I", 1.0, 0.15, 15.0),
    "II": OccupancyDensityClass("II", 2.5, 0.25, 10.0),
    "III": OccupancyDensityClass("III", 5.5, 0.27, 5.0),
    "IV": OccupancyDensityClass("IV", 14.0, 0.42, 3.0),
    "V": OccupancyDensityClass("V", 20.0, 0.40, 2.0),
}

TABLE_G_11_APPLIANCE_HEAT_FLOW: dict[str, ApplianceGainDefault] = {
    "office": ApplianceGainDefault("office", 15.0, 0.20, 3.0),
    "education": ApplianceGainDefault("education", 5.0, 0.15, 1.0),
    "health_care_clinical": ApplianceGainDefault("health_care_clinical", 8.0, 0.50, 4.0),
    "health_care_not_clinical": ApplianceGainDefault("health_care_not_clinical", 15.0, 0.20, 3.0),
    "catering": ApplianceGainDefault("catering", 10.0, 0.25, 3.0),
    "shop": ApplianceGainDefault("shop", 10.0, 0.25, 3.0),
    "assembly": ApplianceGainDefault("assembly", 5.0, 0.20, 1.0),
    "accommodation": ApplianceGainDefault("accommodation", 4.0, 0.50, 2.0),
    "cell_and_penitentiary": ApplianceGainDefault("cell_and_penitentiary", 4.0, 0.50, 2.0),
    "sports": ApplianceGainDefault("sports", 4.0, 0.25, 1.0),
}

_TABLE_G12_CATEGORIES = [
    "single_family_houses", "apartment_blocks", "offices", "education_buildings", "hospitals",
    "restaurants", "trade_services", "sports_facilities", "meeting_halls", "industrial_buildings",
    "warehouses", "indoor_swimming_pools",
]
_TABLE_G12_VALUES = {
    "winter_setpoint_deg_c": [20, 20, 20, 20, 22, 20, 20, 18, 20, 18, 18, 28],
    "summer_setpoint_deg_c": [26, 26, 26, 26, 26, 26, 26, 26, 26, 26, 26, 28],
    "area_per_person_m2_per_person": [60, 40, 20, 10, 30, 5, 10, 20, 5, 20, 100, 20],
    "average_heat_flow_per_person_w": [70, 70, 80, 70, 80, 100, 90, 100, 80, 100, 100, 60],
    "metabolic_gain_w_m2": [1.2, 1.8, 4.0, 7.0, 2.7, 20.0, 9.0, 5.0, 16.0, 5.0, 1.0, 3.0],
    "presence_time_h_per_day": [12, 12, 6, 4, 16, 3, 4, 6, 3, 6, 6, 4],
    "annual_electricity_use_kwh_m2": [20, 30, 20, 10, 30, 30, 30, 10, 20, 20, 6, 60],
    "fraction_electricity_inside_conditioned_part": [0.7, 0.7, 0.9, 0.9, 0.7, 0.7, 0.8, 0.9, 0.8, 0.9, 0.9, 0.7],
    "airflow_external_m3_h_m2": [0.7, 0.7, 0.7, 0.7, 1.0, 1.2, 0.7, 0.7, 1.0, 0.7, 0.3, 0.7],
    "airflow_external_m3_h_person": [42, 28, 14, 7, 30, 6, 7, 14, 5, 14, 30, 14],
    "dhw_heating_need_kwh_m2": [10, 20, 10, 10, 30, 60, 10, 80, 10, 10, 1.4, 80],
}
TABLE_G_12_CONVENTIONAL_OCCUPANCY_INPUTS: dict[str, ConventionalOccupancyInput] = {
    category: ConventionalOccupancyInput(
        building_category=category,
        **{name: values[i] for name, values in _TABLE_G12_VALUES.items()},
    )
    for i, category in enumerate(_TABLE_G12_CATEGORIES)
}


def _finite(name: str, value: float) -> float:
    value = float(value)
    if not isfinite(value):
        raise AnnexGValueError(f"{name} must be finite, got {value!r}")
    return value


def _non_negative(name: str, value: float) -> float:
    value = _finite(name, value)
    if value < 0:
        raise AnnexGValueError(f"{name} must be >= 0, got {value!r}")
    return value


def _fraction(name: str, value: float) -> float:
    value = _finite(name, value)
    if not 0.0 <= value <= 1.0:
        raise AnnexGValueError(f"{name} must be in [0, 1], got {value!r}")
    return value


def _orientation_group(orientation: str) -> str:
    orientation = orientation.upper()
    if orientation in {"E", "W", "E/W"}:
        return "E/W"
    if orientation in {"N", "S"}:
        return orientation
    raise AnnexGValueError("orientation must be one of N, E, S, W, E/W")


def eq_g_1_corrected_opaque_u_value_w_m2k(u_op_mn_w_m2k: float, delta_u_tb_w_m2k: float) -> float:
    """Annex G Eq. (G.1): ``U_op,corr = U_op,mn + ΔU_tb``."""

    return _non_negative("u_op_mn_w_m2k", u_op_mn_w_m2k) + _non_negative("delta_u_tb_w_m2k", delta_u_tb_w_m2k)


def default_delta_u_tb_from_table_g1(u_op_mn_w_m2k: float) -> float:
    """Return Table G.1 default thermal-bridge U-value surcharge."""

    u = _non_negative("u_op_mn_w_m2k", u_op_mn_w_m2k)
    for rule in TABLE_G_1_THERMAL_BRIDGE_SURCHARGE:
        low_ok = rule.lower_inclusive_w_m2k is None or u >= rule.lower_inclusive_w_m2k
        high_ok = rule.upper_exclusive_w_m2k is None or u < rule.upper_exclusive_w_m2k
        if low_ok and high_ok:
            return rule.delta_u_tb_w_m2k
    raise AnnexGValueError(f"no Table G.1 rule matched U_op,mn={u}")


def corrected_opaque_u_value_default_w_m2k(u_op_mn_w_m2k: float) -> float:
    """Apply Eq. (G.1) using the Table G.1 default surcharge."""

    return eq_g_1_corrected_opaque_u_value_w_m2k(u_op_mn_w_m2k, default_delta_u_tb_from_table_g1(u_op_mn_w_m2k))


def default_nocturnal_insulation_fshut(
    accumulated_delta_t_shutter_closed_kh: float,
    accumulated_delta_t_total_kh: float,
) -> float:
    """G.2.2.2 default ratio for closed-shutter accumulated temperature difference."""

    closed = _non_negative("accumulated_delta_t_shutter_closed_kh", accumulated_delta_t_shutter_closed_kh)
    total = _non_negative("accumulated_delta_t_total_kh", accumulated_delta_t_total_kh)
    if total <= 0:
        raise AnnexGValueError("accumulated_delta_t_total_kh must be > 0")
    return closed / total


def default_extra_ventilation_time_fraction() -> float:
    """G.3 default free-cooling/night-ventilation operation fraction, 23:00--07:00."""

    return 8.0 / 24.0


def default_extra_ventilation_effectiveness_factor() -> float:
    """G.3 default ``c_ve,eff,extra`` value."""

    return 1.0


def glazing_gn_from_table_g2(glazing_type: str) -> float:
    """Return Table G.2 total solar energy transmittance at normal incidence."""

    try:
        return TABLE_G_2_GLAZING_GN[glazing_type]
    except KeyError as exc:
        raise AnnexGValueError(f"unknown Table G.2 glazing_type {glazing_type!r}") from exc


def curtain_reduction_factor_from_table_g3(
    curtain_type: str,
    absorption: float,
    transmission: float,
    position: CurtainPosition,
) -> float:
    """Return a Table G.3 curtain reduction factor for an exact listed row."""

    pos = position.lower()
    if pos not in {"inside", "outside"}:
        raise AnnexGValueError("position must be 'inside' or 'outside'")
    absorption = _fraction("absorption", absorption)
    transmission = _fraction("transmission", transmission)
    for row in TABLE_G_3_CURTAIN_REDUCTION_FACTORS:
        if (
            row.curtain_type == curtain_type
            and isclose(row.absorption, absorption, abs_tol=1e-12)
            and isclose(row.transmission, transmission, abs_tol=1e-12)
        ):
            return row.reduction_inside if pos == "inside" else row.reduction_outside
    raise AnnexGValueError("no exact Table G.3 curtain row found")


def g_value_with_permanent_curtain(g_glazing: float, reduction_factor: float) -> float:
    """G.5.2: multiply glazing g-value by permanent-curtain reduction factor."""

    return _fraction("g_glazing", g_glazing) * _fraction("reduction_factor", reduction_factor)


def movable_shading_is_on(incident_solar_irradiance_w_m2: float, threshold_w_m2: float = 300.0) -> bool:
    """G.5.3.1 default control: shading is on above 300 W/m²."""

    return _non_negative("incident_solar_irradiance_w_m2", incident_solar_irradiance_w_m2) > _non_negative("threshold_w_m2", threshold_w_m2)


def weighted_fwith_from_hourly_irradiance(values_w_m2: Sequence[float], threshold_w_m2: float = 300.0) -> float:
    """G.5.3.2 weighted monthly fraction: sum(I > threshold) / sum(I)."""

    if not values_w_m2:
        raise AnnexGValueError("values_w_m2 must not be empty")
    threshold = _non_negative("threshold_w_m2", threshold_w_m2)
    total = 0.0
    above = 0.0
    for i, value in enumerate(values_w_m2):
        v = _non_negative(f"values_w_m2[{i}]", value)
        total += v
        if v > threshold:
            above += v
    if total <= 0:
        return 0.0
    return above / total


def table_g4_fwith(city: str, month: int | str, orientation: str) -> float:
    """Lookup the example movable-shading reduction factor from Table G.4."""

    city_key = city.lower().replace(" ", "_")
    orientation_key = orientation.upper()
    if city_key not in TABLE_G_4_MOVABLE_SHADING_FWITH:
        raise AnnexGValueError(f"unknown Table G.4 city {city!r}")
    try:
        return TABLE_G_4_MOVABLE_SHADING_FWITH[city_key][month][orientation_key]
    except KeyError as exc:
        raise AnnexGValueError("unknown Table G.4 month/orientation") from exc


def eq_g_2_shading_factor_external_obstacles(f_hor: float, f_ov: float, f_fin: float) -> float:
    """Annex G Eq. (G.2): ``F_sh = F_hor * F_ov * F_fin``."""

    return _fraction("f_hor", f_hor) * _fraction("f_ov", f_ov) * _fraction("f_fin", f_fin)


def eq_g_3_horizon_shading_hourly(
    solar_height_deg: float,
    horizon_angle_deg: float,
    direct_solar_radiation_on_facade: float,
    total_solar_radiation_on_facade: float,
) -> float:
    """Annex G Eq. (G.3) hourly horizon partial shading factor."""

    sh = _finite("solar_height_deg", solar_height_deg)
    alpha = _finite("horizon_angle_deg", horizon_angle_deg)
    r_dir = _non_negative("direct_solar_radiation_on_facade", direct_solar_radiation_on_facade)
    r_tot = _non_negative("total_solar_radiation_on_facade", total_solar_radiation_on_facade)
    if r_tot <= 0:
        raise AnnexGValueError("total_solar_radiation_on_facade must be > 0")
    if sh < alpha:
        return max(0.0, min(1.0, 1.0 - r_dir / r_tot))
    return 1.0


def eq_g_4_overhang_direct_factor(overhang_angle_deg: float, solar_height_deg: float) -> float:
    """Annex G Eq. (G.4): overhang direct-radiation partial factor."""

    alpha = _non_negative("overhang_angle_deg", overhang_angle_deg)
    sh = _finite("solar_height_deg", solar_height_deg)
    denom = tan(radians(90.0 - sh))
    if abs(denom) < 1e-12:
        return 0.0
    return max(0.0, 1.0 - (0.5 * tan(radians(alpha)) / denom))


def eq_g_5_overhang_diffuse_factor(overhang_angle_deg: float) -> float:
    """Annex G Eq. (G.5): overhang diffuse-radiation partial factor."""

    alpha = _non_negative("overhang_angle_deg", overhang_angle_deg)
    if alpha > 90.0:
        raise AnnexGValueError("overhang_angle_deg must be <= 90 for Eq. (G.5)")
    return 1.0 - alpha / 90.0


def eq_g_6_overhang_total_factor(f_ov_dir: float, r_dir: float, f_ov_dif: float, r_dif: float, r_tot: float) -> float:
    """Annex G Eq. (G.6): total overhang factor from direct/diffuse/reflected shares."""

    f_dir = _fraction("f_ov_dir", f_ov_dir)
    f_dif = _fraction("f_ov_dif", f_ov_dif)
    r_dir = _non_negative("r_dir", r_dir)
    r_dif = _non_negative("r_dif", r_dif)
    r_tot = _non_negative("r_tot", r_tot)
    if r_tot <= 0:
        raise AnnexGValueError("r_tot must be > 0")
    return (f_dir * r_dir + f_dif * r_dif + 1.0 - r_tot) / r_tot


def _lookup_shading_table(table: Mapping[int, Mapping[int, Mapping[str, float]]], latitude_deg: int, angle_deg: int, orientation: str) -> float:
    lat = int(latitude_deg)
    ang = int(angle_deg)
    group = _orientation_group(orientation)
    try:
        return table[lat][ang][group]
    except KeyError as exc:
        raise AnnexGValueError("lookup not available for this latitude/angle/orientation; interpolate externally if required") from exc


def table_g5_horizon_factor(latitude_deg: int, horizon_angle_deg: int, orientation: str) -> float:
    """Exact Table G.5 lookup for horizon shading factor."""

    return _lookup_shading_table(TABLE_G_5_HORIZON_FHOR, latitude_deg, horizon_angle_deg, orientation)


def table_g6_overhang_factor(latitude_deg: int, overhang_angle_deg: int, orientation: str) -> float:
    """Exact Table G.6 lookup for overhang shading factor."""

    return _lookup_shading_table(TABLE_G_6_OVERHANG_FOV, latitude_deg, overhang_angle_deg, orientation)


def table_g7_fin_factor(latitude_deg: int, fin_angle_deg: int, orientation: str) -> float:
    """Exact Table G.7 lookup for fin shading factor."""

    return _lookup_shading_table(TABLE_G_7_FINS_FFIN, latitude_deg, fin_angle_deg, orientation)


def eq_g_7_average_internal_heat_gains(
    conditioned_floor_area_m2: float,
    conditioned_floor_area_per_person_m2: float,
    average_heat_gain_per_person: float,
    fraction_electricity_inside: float,
    electricity_use_per_reference_floor_area: float,
) -> float:
    """Annex G Eq. (G.7): average internal heat gains from occupancy/electricity.

    The equation is unit-generic for the heat/electricity terms. Use consistent
    units for ``average_heat_gain_per_person`` and
    ``electricity_use_per_reference_floor_area``.
    """

    a_f = _non_negative("conditioned_floor_area_m2", conditioned_floor_area_m2)
    a_p = _non_negative("conditioned_floor_area_per_person_m2", conditioned_floor_area_per_person_m2)
    if a_p <= 0:
        raise AnnexGValueError("conditioned_floor_area_per_person_m2 must be > 0")
    q_p = _finite("average_heat_gain_per_person", average_heat_gain_per_person)
    f_e = _fraction("fraction_electricity_inside", fraction_electricity_inside)
    q_e = _finite("electricity_use_per_reference_floor_area", electricity_use_per_reference_floor_area)
    return a_f * (q_p / a_p + f_e * q_e)


def residential_gain_from_table_g8(day_group: str, hours: str, area_type: Literal["living", "other"]) -> float:
    """Exact Table G.8 residential heat-flow lookup."""

    for row in TABLE_G_8_RESIDENTIAL_GAINS:
        if row.day_group == day_group and row.hours == hours:
            return row.living_room_plus_kitchen_w_m2 if area_type == "living" else row.other_conditioned_areas_w_m2
    raise AnnexGValueError("no exact Table G.8 row found")


def office_gain_from_table_g9(day_group: str, hours: str, area_type: Literal["office", "other"]) -> float:
    """Exact Table G.9 office heat-flow lookup."""

    for row in TABLE_G_9_OFFICE_GAINS:
        if row.day_group == day_group and row.hours == hours:
            return row.office_spaces_w_m2 if area_type == "office" else row.other_rooms_lobbies_corridors_w_m2
    raise AnnexGValueError("no exact Table G.9 row found")


def occupant_heat_flow_from_table_g10(class_id: str) -> OccupancyDensityClass:
    """Return Table G.10 non-residential occupant heat-flow defaults."""

    try:
        return TABLE_G_10_OCCUPANT_HEAT_FLOW[class_id]
    except KeyError as exc:
        raise AnnexGValueError(f"unknown Table G.10 occupation density class {class_id!r}") from exc


def appliance_heat_flow_from_table_g11(building_use: str) -> ApplianceGainDefault:
    """Return Table G.11 non-residential appliance heat-flow defaults."""

    try:
        return TABLE_G_11_APPLIANCE_HEAT_FLOW[building_use]
    except KeyError as exc:
        raise AnnexGValueError(f"unknown Table G.11 building_use {building_use!r}") from exc


def conventional_occupancy_input_from_table_g12(building_category: str) -> ConventionalOccupancyInput:
    """Return Table G.12 conventional occupancy input data for a building category."""

    try:
        return TABLE_G_12_CONVENTIONAL_OCCUPANCY_INPUTS[building_category]
    except KeyError as exc:
        raise AnnexGValueError(f"unknown Table G.12 building_category {building_category!r}") from exc


def run_annex_g_self_checks() -> dict[str, Any]:
    """Run deterministic checks for Annex G defaults and simplified equations."""

    checks = [
        {"check": "eq_g_1_and_table_g1_low_u", "pass": corrected_opaque_u_value_default_w_m2k(0.30) == 0.40},
        {"check": "eq_g_1_and_table_g1_mid_u", "pass": corrected_opaque_u_value_default_w_m2k(0.50) == 0.55},
        {"check": "eq_g_1_and_table_g1_high_u", "pass": corrected_opaque_u_value_default_w_m2k(0.90) == 0.90},
        {"check": "nocturnal_fshut_ratio", "pass": default_nocturnal_insulation_fshut(20.0, 80.0) == 0.25},
        {"check": "g3_extra_ventilation_defaults", "pass": isclose(default_extra_ventilation_time_fraction(), 1.0/3.0) and default_extra_ventilation_effectiveness_factor() == 1.0},
        {"check": "table_g2_glazing", "pass": glazing_gn_from_table_g2("double_glazing_selective_low_e") == 0.67},
        {"check": "table_g3_curtain", "pass": curtain_reduction_factor_from_table_g3("white_venetian_blinds", 0.1, 0.3, "outside") == 0.35},
        {"check": "movable_shading_threshold", "pass": movable_shading_is_on(301.0) and not movable_shading_is_on(300.0)},
        {"check": "weighted_fwith", "pass": isclose(weighted_fwith_from_hourly_irradiance([100.0, 400.0, 500.0]), 900.0/1000.0)},
        {"check": "table_g4_lookup", "pass": table_g4_fwith("paris", 1, "S") == 0.58 and table_g4_fwith("rome", "annual", "E") == 0.69},
        {"check": "eq_g_2", "pass": eq_g_2_shading_factor_external_obstacles(0.9, 0.8, 0.7) == 0.504},
        {"check": "eq_g_3", "pass": eq_g_3_horizon_shading_hourly(10.0, 20.0, 30.0, 100.0) == 0.7 and eq_g_3_horizon_shading_hourly(30.0, 20.0, 30.0, 100.0) == 1.0},
        {"check": "eq_g_4_g5", "pass": isclose(eq_g_4_overhang_direct_factor(0.0, 45.0), 1.0) and isclose(eq_g_5_overhang_diffuse_factor(45.0), 0.5)},
        {"check": "eq_g_6", "pass": isclose(eq_g_6_overhang_total_factor(0.8, 0.6, 0.5, 0.3, 1.0), 0.63)},
        {"check": "tables_g5_g6_g7", "pass": table_g5_horizon_factor(55, 20, "E") == 0.75 and table_g6_overhang_factor(65, 45, "N") == 0.80 and table_g7_fin_factor(45, 60, "S") == 0.72},
        {"check": "tables_g8_g9", "pass": residential_gain_from_table_g8("average", "average", "other") == 3.0 and office_gain_from_table_g9("average", "average", "office") == 7.4},
        {"check": "tables_g10_g11", "pass": occupant_heat_flow_from_table_g10("III").occupant_heat_flow_w_m2 == 5.0 and appliance_heat_flow_from_table_g11("office").average_heat_flow_w_m2 == 3.0},
        {"check": "table_g12", "pass": conventional_occupancy_input_from_table_g12("hospitals").winter_setpoint_deg_c == 22 and conventional_occupancy_input_from_table_g12("warehouses").dhw_heating_need_kwh_m2 == 1.4},
        {"check": "eq_g_7", "pass": isclose(eq_g_7_average_internal_heat_gains(100.0, 20.0, 80.0, 0.9, 20.0), 2200.0)},
    ]
    return {
        "implemented_annex_g_equation_ids": sorted(IMPLEMENTED_ANNEX_G_EQUATION_IDS),
        "implemented_annex_g_equation_count": len(IMPLEMENTED_ANNEX_G_EQUATION_IDS),
        "implemented_annex_g_table_ids": sorted(IMPLEMENTED_ANNEX_G_TABLE_IDS),
        "implemented_annex_g_table_count": len(IMPLEMENTED_ANNEX_G_TABLE_IDS),
        "checks": checks,
        "all_checks_pass": all(c["pass"] for c in checks),
        "sample_values": {
            "u_corr_default_0_3": corrected_opaque_u_value_default_w_m2k(0.30),
            "paris_january_south_fwith": table_g4_fwith("paris", 1, "S"),
            "horizon_55_20_e_w": table_g5_horizon_factor(55, 20, "E/W"),
            "office_conventional_inputs": conventional_occupancy_input_from_table_g12("offices").__dict__,
        },
    }
