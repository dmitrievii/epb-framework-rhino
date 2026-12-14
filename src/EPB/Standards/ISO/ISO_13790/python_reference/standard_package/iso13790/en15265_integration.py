"""EN 15265 hourly climate integration for ISO 13790 Annex J.

ISO 13790 Annex J uses EN 15265:2007 Test Case 6 and states that the
hourly climate data are found in EN 15265.  This module provides the data
contract, validation helpers, monthly climate checks against ISO 13790 Table J.2,
and a deterministic Annex C 5R1C reproduction attempt against Table J.3.

Important: the EN 15265 climate data are now supplied as a user-provided CSV
file in ``data/en15265/en15265_case6_hourly.csv``.  The original standards are
not bundled in the package.
"""
from __future__ import annotations

from dataclasses import dataclass
import csv
from pathlib import Path
from typing import Sequence, Any

from .annex_c import AnnexCNetwork, AnnexCHourInput, calculate_actual_load_one_hour
from .annex_j import TABLE_J2_CLIMATE, TABLE_J3_SIMPLE_HOURLY_RESULTS_KWH, TABLE_J3_SIMPLE_HOURLY_YEARLY_RESULTS_KWH

PACKAGE_ROOT = Path(__file__).resolve().parents[1]

REQUIRED_EN15265_COLUMNS = [
    "hour_index",             # 1..8760
    "month",                  # 1..12
    "day_of_week",            # 1..7, convention documented with data source, Monday=1 in packaged data
    "hour_of_day",            # 0..23 in packaged data
    "theta_e_degC",           # external air temperature
    "solar_west_w_m2",        # incident solar irradiance on west-facing wall for case 6
]

OPTIONAL_EN15265_COLUMNS = [
    "direct_normal_w_m2",
    "diffuse_horizontal_w_m2",
    "solar_time_hour_of_day",
    "legal_time_offset_h",
    "legal_day_of_week",
    "legal_hour_of_day",
    "solar_north_w_m2",
    "solar_east_w_m2",
    "solar_south_w_m2",
    "solar_horizontal_w_m2",
    "solar_height_deg",
    "solar_azimuth_deg",
]


@dataclass(frozen=True)
class EN15265HourRecord:
    hour_index: int
    month: int
    day_of_week: int
    hour_of_day: int
    theta_e_degC: float
    solar_west_w_m2: float
    direct_normal_w_m2: float | None = None
    diffuse_horizontal_w_m2: float | None = None
    solar_time_hour_of_day: int | None = None
    legal_time_offset_h: int | None = None
    legal_day_of_week: int | None = None
    legal_hour_of_day: int | None = None
    solar_north_w_m2: float | None = None
    solar_east_w_m2: float | None = None
    solar_south_w_m2: float | None = None
    solar_horizontal_w_m2: float | None = None
    solar_height_deg: float | None = None
    solar_azimuth_deg: float | None = None


def _to_int(row: dict[str, str], key: str) -> int:
    return int(float(row[key]))


def _to_float(row: dict[str, str], key: str) -> float:
    return float(row[key])


def _optional_float(row: dict[str, str], key: str) -> float | None:
    value = row.get(key, "")
    if value is None or str(value).strip() == "":
        return None
    return float(value)


def _optional_int(row: dict[str, str], key: str) -> int | None:
    value = row.get(key, "")
    if value is None or str(value).strip() == "":
        return None
    return int(float(value))


def load_en15265_hourly_csv(path: str | Path) -> list[EN15265HourRecord]:
    """Load EN 15265 hourly climate CSV using the package contract."""
    path = Path(path)
    with path.open("r", newline="", encoding="utf-8-sig") as f:
        reader = csv.DictReader(f)
        missing = [c for c in REQUIRED_EN15265_COLUMNS if c not in (reader.fieldnames or [])]
        if missing:
            raise ValueError(f"Missing required EN 15265 CSV columns: {missing}")
        records = [
            EN15265HourRecord(
                hour_index=_to_int(row, "hour_index"),
                month=_to_int(row, "month"),
                day_of_week=_to_int(row, "day_of_week"),
                hour_of_day=_to_int(row, "hour_of_day"),
                theta_e_degC=_to_float(row, "theta_e_degC"),
                solar_west_w_m2=_to_float(row, "solar_west_w_m2"),
                direct_normal_w_m2=_optional_float(row, "direct_normal_w_m2"),
                diffuse_horizontal_w_m2=_optional_float(row, "diffuse_horizontal_w_m2"),
                solar_time_hour_of_day=_optional_int(row, "solar_time_hour_of_day"),
                legal_time_offset_h=_optional_int(row, "legal_time_offset_h"),
                legal_day_of_week=_optional_int(row, "legal_day_of_week"),
                legal_hour_of_day=_optional_int(row, "legal_hour_of_day"),
                solar_north_w_m2=_optional_float(row, "solar_north_w_m2"),
                solar_east_w_m2=_optional_float(row, "solar_east_w_m2"),
                solar_south_w_m2=_optional_float(row, "solar_south_w_m2"),
                solar_horizontal_w_m2=_optional_float(row, "solar_horizontal_w_m2"),
                solar_height_deg=_optional_float(row, "solar_height_deg"),
                solar_azimuth_deg=_optional_float(row, "solar_azimuth_deg"),
            )
            for row in reader
        ]
    validate_en15265_hourly_records(records)
    return records


def validate_en15265_hourly_records(records: Sequence[EN15265HourRecord]) -> None:
    if len(records) != 8760:
        raise ValueError(f"Expected 8760 hourly records, got {len(records)}")
    actual = [r.hour_index for r in records]
    if actual != list(range(1, 8761)):
        raise ValueError("hour_index must be exactly 1..8760 in order")
    for r in records:
        if not 1 <= r.month <= 12:
            raise ValueError(f"Invalid month at hour {r.hour_index}: {r.month}")
        if not 1 <= r.day_of_week <= 7:
            raise ValueError(f"Invalid day_of_week at hour {r.hour_index}: {r.day_of_week}")
        if not 0 <= r.hour_of_day <= 23:
            raise ValueError(f"Invalid hour_of_day at hour {r.hour_index}: {r.hour_of_day}")
        if r.legal_day_of_week is not None and not 1 <= r.legal_day_of_week <= 7:
            raise ValueError(f"Invalid legal_day_of_week at hour {r.hour_index}: {r.legal_day_of_week}")
        if r.legal_hour_of_day is not None and not 0 <= r.legal_hour_of_day <= 23:
            raise ValueError(f"Invalid legal_hour_of_day at hour {r.hour_index}: {r.legal_hour_of_day}")


def packaged_en15265_data_path() -> Path:
    return PACKAGE_ROOT / "data/en15265/en15265_case6_hourly.csv"


def load_packaged_en15265_case6_hourly() -> list[EN15265HourRecord]:
    return load_en15265_hourly_csv(packaged_en15265_data_path())


def monthly_mean_external_temperature(records: Sequence[EN15265HourRecord]) -> list[float]:
    validate_en15265_hourly_records(records)
    return [sum(r.theta_e_degC for r in records if r.month == m) / len([r for r in records if r.month == m]) for m in range(1, 13)]


def monthly_mean_west_solar(records: Sequence[EN15265HourRecord]) -> list[float]:
    validate_en15265_hourly_records(records)
    return [sum(r.solar_west_w_m2 for r in records if r.month == m) / len([r for r in records if r.month == m]) for m in range(1, 13)]


def compare_monthly_climate_to_iso13790_table_j2(
    records: Sequence[EN15265HourRecord],
    *,
    theta_tolerance_degC: float = 0.11,
    solar_tolerance_w_m2: float = 0.75,
) -> dict[str, Any]:
    """Compare hourly EN 15265 aggregation to ISO 13790 Annex J Table J.2.

    Table J.2 is rounded: external temperature is given to 0.1 °C and west solar
    radiation to integer W/m2.  Tolerances therefore reflect printed precision.
    """
    theta = monthly_mean_external_temperature(records)
    solar = monthly_mean_west_solar(records)
    rows = []
    for i, ref in enumerate(TABLE_J2_CLIMATE):
        t_err = theta[i] - ref["theta_e_degC"]
        s_err = solar[i] - ref["i_sol_w_m2"]
        rows.append({
            "month": ref["month"],
            "theta_calc_degC": theta[i],
            "theta_ref_degC": ref["theta_e_degC"],
            "theta_error_degC": t_err,
            "theta_pass": abs(t_err) <= theta_tolerance_degC,
            "solar_west_calc_w_m2": solar[i],
            "solar_west_ref_w_m2": ref["i_sol_w_m2"],
            "solar_west_error_w_m2": s_err,
            "solar_pass": abs(s_err) <= solar_tolerance_w_m2,
        })
    return {
        "theta_tolerance_degC": theta_tolerance_degC,
        "solar_tolerance_w_m2": solar_tolerance_w_m2,
        "rows": rows,
        "all_pass": all(r["theta_pass"] and r["solar_pass"] for r in rows),
    }


def _is_occupied(
    record: EN15265HourRecord,
    *,
    weekday_values: set[int] | None = None,
    occupied_start_hour: int = 8,
    occupied_end_hour: int = 18,
) -> bool:
    weekday_values = weekday_values or {1, 2, 3, 4, 5}
    return record.day_of_week in weekday_values and occupied_start_hour <= record.hour_of_day < occupied_end_hour


def annex_j_case6_network_for_record(
    record: EN15265HourRecord,
    *,
    h_window_w_k: float = 16.6,
    h_opaque_w_k: float = 1.51,
    area_floor_m2: float = 19.8,
    area_total_internal_m2: float | None = None,
    area_mass_m2: float | None = None,
    heat_capacity_m_j_k: float | None = None,
    ventilation_day_m3_h: float = 55.4,
    ventilation_night_m3_h: float = 0.0,
    air_heat_capacity_j_m3k: float = 1200.0,
) -> AnnexCNetwork:
    """Build the variable-ventilation Annex C network for ISO 13790 Annex J Table J.3.

    Defaults follow the Table J.3 simple-hourly input block where possible:
    H_window=16.6 W/K, H_opaque=1.51 W/K, A_f=19.8 m2.  For the 5R1C dynamic
    split, the default mass parameters use inertia level 4/heavy from the simple
    hourly input table: C_m=260000*A_f J/K and A_m=3.0*A_f m2.  These defaults
    are explicit because Annex J gives only an inertia class in Table J.3.
    """
    occupied = _is_occupied(record)
    qv_m3_h = ventilation_day_m3_h if occupied else ventilation_night_m3_h
    h_ve = air_heat_capacity_j_m3k * qv_m3_h / 3600.0
    return AnnexCNetwork.from_basic_inputs(
        area_floor_m2=area_floor_m2,
        area_total_internal_m2=area_total_internal_m2 if area_total_internal_m2 is not None else 4.5 * area_floor_m2,
        area_mass_m2=area_mass_m2 if area_mass_m2 is not None else 3.0 * area_floor_m2,
        heat_capacity_m_j_k=heat_capacity_m_j_k if heat_capacity_m_j_k is not None else 260000.0 * area_floor_m2,
        h_tr_w_w_k=h_window_w_k,
        h_tr_op_w_k=h_opaque_w_k,
        h_ve_w_k=h_ve,
    )


def annex_j_case6_hour_input_from_record(
    record: EN15265HourRecord,
    *,
    phi_int_day_w: float = 396.0,
    phi_int_night_w: float = 0.0,
    theta_air_h_set_day_degC: float = 20.0,
    theta_air_h_set_night_degC: float = -100.0,
    theta_air_c_set_day_degC: float = 26.0,
    theta_air_c_set_night_degC: float = 100.0,
    solar_aperture_west_m2: float = 1.44,
) -> AnnexCHourInput:
    occupied = _is_occupied(record)
    return AnnexCHourInput(
        theta_e_deg_c=record.theta_e_degC,
        theta_sup_deg_c=record.theta_e_degC,
        phi_int_w=phi_int_day_w if occupied else phi_int_night_w,
        phi_sol_w=record.solar_west_w_m2 * solar_aperture_west_m2,
        theta_air_h_set_deg_c=theta_air_h_set_day_degC if occupied else theta_air_h_set_night_degC,
        theta_air_c_set_deg_c=theta_air_c_set_day_degC if occupied else theta_air_c_set_night_degC,
        phi_h_max_w=1.0e9,
        phi_c_max_w=-1.0e9,
    )


def run_annex_j_simple_hourly_with_en15265_records(
    records: Sequence[EN15265HourRecord],
    *,
    theta_m_initial_degC: float = 18.0,
    tolerance_kwh: float = 10.0,
) -> dict[str, Any]:
    """Run Annex C simple-hourly solver over EN 15265 records and compare to Table J.3.

    The run uses the implemented Annex C equations and Table J.3 input block.
    It is intentionally reported as a reproduction attempt because small deviations
    remain possible due to ambiguity in the printed inertia-class input and timing
    convention of the worked example.
    """
    validate_en15265_hourly_records(records)
    theta_m_prev = theta_m_initial_degC
    heating = [0.0] * 12
    cooling = [0.0] * 12
    internal_gains = [0.0] * 12
    for record in records:
        network = annex_j_case6_network_for_record(record)
        hour_input = annex_j_case6_hour_input_from_record(record)
        result = calculate_actual_load_one_hour(network=network, hour=hour_input, theta_m_t_prev_deg_c=theta_m_prev)
        theta_m_prev = result.theta_m_t_deg_c
        month_index = record.month - 1
        if result.phi_hc_nd_ac_w >= 0:
            heating[month_index] += result.phi_hc_nd_ac_w / 1000.0
        else:
            cooling[month_index] += result.phi_hc_nd_ac_w / 1000.0
        internal_gains[month_index] += hour_input.phi_int_w / 1000.0
    comparison = compare_to_annex_j_table_j3(heating, cooling, internal_gains, tolerance_kwh=tolerance_kwh)
    comparison["calculated_yearly"] = {
        "heating_kwh": sum(heating),
        "cooling_kwh": sum(cooling),
        "internal_gains_kwh": sum(internal_gains),
    }
    comparison["reference_yearly"] = {
        "heating_kwh": TABLE_J3_SIMPLE_HOURLY_YEARLY_RESULTS_KWH["heating"],
        "cooling_kwh": TABLE_J3_SIMPLE_HOURLY_YEARLY_RESULTS_KWH["cooling"],
        "internal_gains_kwh": TABLE_J3_SIMPLE_HOURLY_YEARLY_RESULTS_KWH["internal_gains"],
    }
    return comparison


def compare_to_annex_j_table_j3(
    heating_kwh: Sequence[float],
    cooling_kwh: Sequence[float],
    internal_gains_kwh: Sequence[float],
    tolerance_kwh: float = 10.0,
) -> dict[str, Any]:
    comparisons = {}
    for key, calculated, reference in [
        ("heating", list(heating_kwh), TABLE_J3_SIMPLE_HOURLY_RESULTS_KWH["heating"]),
        ("cooling", list(cooling_kwh), TABLE_J3_SIMPLE_HOURLY_RESULTS_KWH["cooling"]),
        ("internal_gains", list(internal_gains_kwh), TABLE_J3_SIMPLE_HOURLY_RESULTS_KWH["internal_gains"]),
    ]:
        rows = []
        for i, (calc, ref) in enumerate(zip(calculated, reference), start=1):
            error = calc - ref
            rows.append({"month": i, "calculated_kwh": calc, "reference_kwh": ref, "error_kwh": error, "pass": abs(error) <= tolerance_kwh})
        comparisons[key] = rows
    all_pass = all(r["pass"] for rows in comparisons.values() for r in rows)
    return {"all_pass": all_pass, "tolerance_kwh": tolerance_kwh, "comparisons": comparisons}


def en15265_integration_status(data_path: str | Path = "data/en15265/en15265_case6_hourly.csv") -> dict[str, Any]:
    path = PACKAGE_ROOT / data_path if not Path(data_path).is_absolute() else Path(data_path)
    status = {
        "data_path": str(path),
        "required_columns": REQUIRED_EN15265_COLUMNS,
        "optional_columns": OPTIONAL_EN15265_COLUMNS,
        "data_file_present": path.exists(),
        "ready_for_annex_j_simple_hourly_reproduction": False,
        "message": "EN 15265 hourly climate data file is not present yet.",
    }
    if not path.exists():
        return status
    try:
        records = load_en15265_hourly_csv(path)
        climate_check = compare_monthly_climate_to_iso13790_table_j2(records)
        table_j3_attempt = run_annex_j_simple_hourly_with_en15265_records(records)
        status.update({
            "records": len(records),
            "ready_for_annex_j_simple_hourly_reproduction": True,
            "message": "EN 15265 hourly climate data file is present and passes schema validation.",
            "monthly_mean_external_temperature_degC": monthly_mean_external_temperature(records),
            "monthly_mean_west_solar_w_m2": monthly_mean_west_solar(records),
            "annex_j_table_j2_climate_check": climate_check,
            "annex_j_table_j3_simple_hourly_attempt": table_j3_attempt,
        })
    except Exception as exc:  # report validation problem without crashing main report
        status.update({"message": f"EN 15265 hourly climate data file is present but failed validation: {exc}"})
    return status


def write_en15265_template(path: str | Path = "data/en15265/en15265_case6_hourly_template.csv") -> Path:
    path = PACKAGE_ROOT / path if not Path(path).is_absolute() else Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("w", newline="", encoding="utf-8") as f:
        writer = csv.writer(f)
        writer.writerow(REQUIRED_EN15265_COLUMNS + OPTIONAL_EN15265_COLUMNS)
    return path


def run_en15265_self_checks() -> dict[str, Any]:
    records = []
    month_lengths = [31,28,31,30,31,30,31,31,30,31,30,31]
    hour_index = 1
    dow = 1
    for month, days in enumerate(month_lengths, start=1):
        for _day in range(days):
            for hour in range(24):
                records.append(EN15265HourRecord(hour_index, month, dow, hour, 10.0, 50.0))
                hour_index += 1
            dow = 1 if dow == 7 else dow + 1
    validate_en15265_hourly_records(records)
    status = en15265_integration_status()
    packaged_ready = status["ready_for_annex_j_simple_hourly_reproduction"]
    climate_pass = bool(status.get("annex_j_table_j2_climate_check", {}).get("all_pass", False))
    checks = [
        {"check": "synthetic_8760_schema_validation", "pass": len(records) == 8760},
        {"check": "monthly_temperature_aggregation", "pass": all(v == 10.0 for v in monthly_mean_external_temperature(records))},
        {"check": "monthly_solar_aggregation", "pass": all(v == 50.0 for v in monthly_mean_west_solar(records))},
        {"check": "missing_data_status_is_non_ready", "pass": en15265_integration_status("data/en15265/non_existing.csv")["ready_for_annex_j_simple_hourly_reproduction"] is False},
        {"check": "packaged_en15265_data_file_present_and_valid", "pass": packaged_ready},
        {"check": "packaged_en15265_monthly_means_match_iso13790_table_j2", "pass": climate_pass},
    ]
    return {
        "checks": checks,
        "all_checks_pass": all(c["pass"] for c in checks),
        "required_columns": REQUIRED_EN15265_COLUMNS,
        "optional_columns": OPTIONAL_EN15265_COLUMNS,
        "integration_status": status,
    }


if __name__ == "__main__":
    print(en15265_integration_status())
