"""Hourly energy-need postprocessing for ISO 52016-1 Clause 6.5.4.2 and 6.5.15."""

from __future__ import annotations

import json
import math
from pathlib import Path
from typing import Any, Mapping, Sequence

from .hourly_load_control_iteration import summarize_hourly_solver_load_control_iteration_6_5_5

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.60_hourly_energy_need_postprocessing_clause_6_5_4_2_6_5_15"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause6542_6515_hourly_energy_need_postprocessing.json"


def _doc(summary: str, equation_table: str, audit_id: str, mathematical_form: str, returns: str, tests: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.4.2 and 6.5.15
        Annex: None
        Equation/Table: {equation_table}
        Audit ID: {audit_id}
        Normative status: normative postprocessing procedure using controlled hourly solver output

    Mathematical form:
        {mathematical_form}

    Parameters:
        input_data:
            Type: dict[str, object]
            Unit: mixed JSON-compatible input data
            Meaning: Runner-facing postprocessing input containing hourly heating/cooling load series or a v0.59 load-control summary/input plus month-index series and time interval.
            Valid range: Load series and month index series must have the same non-zero length; month indices must be integers 1..12; time_interval_h must be positive.
            Source: explicit caller input, v0.59 load-control iteration summary, or v0.59 load-control iteration input.
        signed_combined_load_series_w:
            Type: sequence[float]
            Unit: W
            Meaning: Mode-signed hourly load series, positive for heating and negative for cooling.
            Valid range: finite numeric values.
            Source: controlled hourly load solver or caller.
        heating_load_series_w:
            Type: sequence[float]
            Unit: W
            Meaning: Hourly heating-load magnitudes after load-control split.
            Valid range: finite values >= 0.
            Source: Clause 6.5.5 load-control iteration.
        cooling_load_series_w:
            Type: sequence[float]
            Unit: W
            Meaning: Hourly cooling-load magnitudes after load-control split.
            Valid range: finite values >= 0.
            Source: Clause 6.5.5 load-control iteration.
        month_index_series:
            Type: sequence[int]
            Unit: month index
            Meaning: Month number assigned to each hourly load record.
            Valid range: integers 1..12 and same length as load series.
            Source: explicit time-index/calendar preprocessing.
        time_interval_h:
            Type: float
            Unit: h
            Meaning: Calculation time interval used to convert W to kWh.
            Valid range: > 0.
            Source: explicit input configuration.
        output_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Directory for generated report files.
            Valid range: Writable directory path.
            Source: caller.
        file_stem:
            Type: str
            Unit: filename stem
            Meaning: File stem used for JSON and Markdown report files.
            Valid range: Non-empty filename-compatible string.
            Source: caller.
        summary:
            Type: dict[str, object]
            Unit: mixed summary data
            Meaning: Summary returned by summarize_hourly_energy_need_postprocessing_6_5_4_2_6_5_15.
            Valid range: Mapping returned by this module.
            Source: this module.

    Returns:
        Type: {returns}
        Unit: W, kWh, h, month indices, or report paths depending on function
        Meaning: Split load series, hourly energy series, monthly/annual sensible energy needs, validation flags, or report paths.

    Assumptions:
        - Heating and cooling loads supplied to this module are already controlled hourly load outputs from Clause 6.5.5 or an equivalent explicit input series.
        - Cooling load series are stored as positive magnitudes after load split; signed combined load uses negative cooling before splitting.
        - Month assignment is supplied explicitly; this module does not infer a calendar.

    Sign convention:
        - Signed combined load is positive for heating and negative for cooling.
        - Heating energy need and cooling energy need are reported as positive kWh magnitudes.
        - Zero load contributes zero energy need.

    Unit convention:
        - Load input is W.
        - Time interval is h.
        - Energy output is kWh using explicit W × h / 1000 conversion.

    Applicability:
        - Applies after hourly sensible heating/cooling loads have been obtained from the controlled hourly calculation route.
        - Intended for one-zone or already zone-separated hourly series; assessed-object summation remains an explicit higher-level aggregation.

    Limitations:
        - Does not solve the hourly matrix system itself.
        - Does not run Clause 7.2 verification cases.
        - Does not integrate latent/moisture loads into sensible heating/cooling energy need.

    Raises:
        ValueError: If load series, month indices, time interval, postprocessing input, or report inputs are invalid.
        OSError: If report file writing fails for filesystem reasons.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def _finite_float(value: Any, name: str) -> float:
    if not isinstance(value, (int, float)) or isinstance(value, bool):
        raise ValueError(f"{name} must be a finite numeric value")
    result = float(value)
    if not math.isfinite(result):
        raise ValueError(f"{name} must be finite")
    return result


def _positive_float(value: Any, name: str) -> float:
    result = _finite_float(value, name)
    if result <= 0.0:
        raise ValueError(f"{name} must be greater than zero")
    return result


def _non_negative_float(value: Any, name: str) -> float:
    result = _finite_float(value, name)
    if result < 0.0:
        raise ValueError(f"{name} must be greater than or equal to zero")
    return result


def _finite_series(value: Any, name: str) -> list[float]:
    if isinstance(value, (str, bytes)) or not isinstance(value, Sequence):
        raise ValueError(f"{name} must be a sequence of finite numbers")
    if len(value) == 0:
        raise ValueError(f"{name} must not be empty")
    return [_finite_float(item, f"{name}[{index}]") for index, item in enumerate(value)]


def _non_negative_series(value: Any, name: str) -> list[float]:
    values = _finite_series(value, name)
    return [_non_negative_float(item, f"{name}[{index}]") for index, item in enumerate(values)]


def _month_indices(value: Any, expected_length: int, name: str) -> list[int]:
    if isinstance(value, (str, bytes)) or not isinstance(value, Sequence):
        raise ValueError(f"{name} must be a sequence of month indices")
    if len(value) != expected_length:
        raise ValueError(f"{name} length must match the load series length")
    result: list[int] = []
    for index, item in enumerate(value):
        if not isinstance(item, int) or isinstance(item, bool):
            raise ValueError(f"{name}[{index}] must be an integer month index")
        if item < 1 or item > 12:
            raise ValueError(f"{name}[{index}] must be between 1 and 12")
        result.append(item)
    return result


def load_hourly_energy_need_postprocessing_metadata() -> dict[str, Any]:
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if data.get("package_version") != PACKAGE_VERSION:
        raise ValueError("Unexpected package_version in hourly energy-need postprocessing metadata")
    return data


load_hourly_energy_need_postprocessing_metadata.__doc__ = _doc(
    "Load concise metadata for the Clause 6.5.4.2 / 6.5.15 hourly energy-need postprocessing module.",
    "Clause 6.5.4.2 and Clause 6.5.15 postprocessing metadata",
    "ISO52016_PROC_6_5_4_2_6_5_15_ENERGY_POSTPROCESSING_METADATA",
    "Read-only JSON metadata lookup for the controlled-hourly-load aggregation release gate.",
    "dict[str, object]",
    "tests/test_hourly_energy_need_postprocessing.py::test_load_hourly_energy_need_postprocessing_metadata",
    "load_hourly_energy_need_postprocessing_metadata()['package_version'].startswith('v0.60')",
    "True",
)


def split_signed_combined_load_series_6_5_5_w(signed_combined_load_series_w: Sequence[float]) -> dict[str, list[float]]:
    signed_values = _finite_series(signed_combined_load_series_w, "signed_combined_load_series_w")
    heating = [max(value, 0.0) for value in signed_values]
    cooling = [abs(min(value, 0.0)) for value in signed_values]
    return {
        "heating_load_series_w": heating,
        "cooling_load_series_w": cooling,
    }


split_signed_combined_load_series_6_5_5_w.__doc__ = _doc(
    "Split a mode-signed combined hourly load series into non-negative heating and cooling load magnitudes.",
    "Clause 6.5.5 load sign convention / Equation (34) route",
    "ISO52016_PROC_6_5_5_SIGNED_LOAD_SERIES_SPLIT",
    "Phi_H = max(Phi_HC, 0); Phi_C = abs(min(Phi_HC, 0)).",
    "dict[str, list[float]]",
    "tests/test_hourly_energy_need_postprocessing.py::test_split_signed_combined_load_series_6_5_5_w",
    "split_signed_combined_load_series_6_5_5_w([100.0, -50.0])['cooling_load_series_w']",
    "[0.0, 50.0]",
)


def hourly_load_series_to_energy_series_6_5_4_2_kwh(load_series_w: Sequence[float], time_interval_h: float) -> list[float]:
    loads = _non_negative_series(load_series_w, "load_series_w")
    dt_h = _positive_float(time_interval_h, "time_interval_h")
    return [load_w * dt_h / 1000.0 for load_w in loads]


hourly_load_series_to_energy_series_6_5_4_2_kwh.__doc__ = _doc(
    "Convert a non-negative hourly sensible load magnitude series into hourly energy-need magnitudes.",
    "Clause 6.5.4.2 hourly load-to-energy postprocessing",
    "ISO52016_PROC_6_5_4_2_HOURLY_LOAD_TO_ENERGY_KWH",
    "Q_t = Phi_t * Delta_t_h / 1000.",
    "list[float] in kWh",
    "tests/test_hourly_energy_need_postprocessing.py::test_hourly_load_series_to_energy_series_6_5_4_2_kwh",
    "hourly_load_series_to_energy_series_6_5_4_2_kwh([1000.0], 1.0)",
    "[1.0]",
)


def aggregate_hourly_energy_needs_by_month_6_5_4_2(
    heating_load_series_w: Sequence[float],
    cooling_load_series_w: Sequence[float],
    month_index_series: Sequence[int],
    time_interval_h: float,
) -> dict[str, Any]:
    heating_loads = _non_negative_series(heating_load_series_w, "heating_load_series_w")
    cooling_loads = _non_negative_series(cooling_load_series_w, "cooling_load_series_w")
    if len(heating_loads) != len(cooling_loads):
        raise ValueError("heating_load_series_w and cooling_load_series_w must have the same length")
    months = _month_indices(month_index_series, len(heating_loads), "month_index_series")
    dt_h = _positive_float(time_interval_h, "time_interval_h")
    heating_energy_series = hourly_load_series_to_energy_series_6_5_4_2_kwh(heating_loads, dt_h)
    cooling_energy_series = hourly_load_series_to_energy_series_6_5_4_2_kwh(cooling_loads, dt_h)

    monthly: dict[int, dict[str, Any]] = {}
    for month, q_h_kwh, q_c_kwh in zip(months, heating_energy_series, cooling_energy_series, strict=True):
        row = monthly.setdefault(
            month,
            {
                "month": month,
                "hour_count": 0,
                "time_interval_h": dt_h,
                "sensible_heating_energy_need_kwh": 0.0,
                "sensible_cooling_energy_need_kwh": 0.0,
            },
        )
        row["hour_count"] += 1
        row["sensible_heating_energy_need_kwh"] += q_h_kwh
        row["sensible_cooling_energy_need_kwh"] += q_c_kwh

    monthly_rows = [monthly[month] for month in sorted(monthly)]
    annual_heating_kwh = sum(row["sensible_heating_energy_need_kwh"] for row in monthly_rows)
    annual_cooling_kwh = sum(row["sensible_cooling_energy_need_kwh"] for row in monthly_rows)
    return {
        "audit_id": "ISO52016_PROC_6_5_4_2_MONTHLY_ANNUAL_ENERGY_NEED_AGGREGATION",
        "time_step_count": len(heating_loads),
        "time_interval_h": dt_h,
        "hourly_heating_energy_need_series_kwh": heating_energy_series,
        "hourly_cooling_energy_need_series_kwh": cooling_energy_series,
        "monthly_energy_needs": monthly_rows,
        "annual_sensible_heating_energy_need_kwh": annual_heating_kwh,
        "annual_sensible_cooling_energy_need_kwh": annual_cooling_kwh,
    }


aggregate_hourly_energy_needs_by_month_6_5_4_2.__doc__ = _doc(
    "Aggregate controlled hourly heating and cooling load magnitudes into monthly and annual sensible energy needs.",
    "Clause 6.5.4.2 and Clause 6.5.15 aggregation route",
    "ISO52016_PROC_6_5_4_2_MONTHLY_ANNUAL_ENERGY_NEED_AGGREGATION",
    "Q_H,nd,m = sum(Phi_H,ld,t * Delta_t_h / 1000); Q_C,nd,m = sum(Phi_C,ld,t * Delta_t_h / 1000); annual totals are sums over months.",
    "dict[str, object] containing hourly, monthly, and annual kWh results",
    "tests/test_hourly_energy_need_postprocessing.py::test_aggregate_hourly_energy_needs_by_month_6_5_4_2",
    "aggregate_hourly_energy_needs_by_month_6_5_4_2([1000.0], [0.0], [1], 1.0)['annual_sensible_heating_energy_need_kwh']",
    "1.0",
)


def _extract_load_series_from_postprocessing_input(input_data: Mapping[str, Any]) -> tuple[list[float], list[float], str, dict[str, Any] | None]:
    if "hourly_load_control_summary" in input_data:
        summary = _as_mapping(input_data["hourly_load_control_summary"], "input_data.hourly_load_control_summary")
        heating = _non_negative_series(summary.get("heating_load_series_w"), "hourly_load_control_summary.heating_load_series_w")
        cooling = _non_negative_series(summary.get("cooling_load_series_w"), "hourly_load_control_summary.cooling_load_series_w")
        return heating, cooling, "hourly_load_control_summary", dict(summary)
    if "hourly_load_control_input" in input_data:
        nested_summary = summarize_hourly_solver_load_control_iteration_6_5_5(
            _as_mapping(input_data["hourly_load_control_input"], "input_data.hourly_load_control_input")
        )
        heating = _non_negative_series(nested_summary.get("heating_load_series_w"), "nested_summary.heating_load_series_w")
        cooling = _non_negative_series(nested_summary.get("cooling_load_series_w"), "nested_summary.cooling_load_series_w")
        return heating, cooling, "hourly_load_control_input", nested_summary
    if "signed_combined_load_series_w" in input_data:
        split = split_signed_combined_load_series_6_5_5_w(input_data["signed_combined_load_series_w"])
        return split["heating_load_series_w"], split["cooling_load_series_w"], "signed_combined_load_series_w", None
    heating = _non_negative_series(input_data.get("heating_load_series_w"), "input_data.heating_load_series_w")
    cooling = _non_negative_series(input_data.get("cooling_load_series_w"), "input_data.cooling_load_series_w")
    return heating, cooling, "explicit_heating_cooling_load_series", None


def summarize_hourly_energy_need_postprocessing_6_5_4_2_6_5_15(input_data: Mapping[str, Any]) -> dict[str, Any]:
    data = _as_mapping(input_data, "input_data")
    heating_loads, cooling_loads, source, nested_summary = _extract_load_series_from_postprocessing_input(data)
    if len(heating_loads) != len(cooling_loads):
        raise ValueError("heating and cooling load series must have the same length")
    months = _month_indices(data.get("month_index_series"), len(heating_loads), "input_data.month_index_series")
    time_interval_h = _positive_float(data.get("time_interval_h"), "input_data.time_interval_h")
    aggregation = aggregate_hourly_energy_needs_by_month_6_5_4_2(heating_loads, cooling_loads, months, time_interval_h)
    validation = {
        "valid": True,
        "time_step_count": aggregation["time_step_count"],
        "month_count": len(aggregation["monthly_energy_needs"]),
        "source": source,
        "issues": [],
    }
    return {
        "audit_id": "ISO52016_PROC_6_5_4_2_6_5_15_ENERGY_NEED_POSTPROCESSING_SUMMARY",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "package_version": PACKAGE_VERSION,
        "clause": "6.5.4.2 and 6.5.15",
        "source": source,
        "time_step_count": aggregation["time_step_count"],
        "time_interval_h": aggregation["time_interval_h"],
        "heating_load_series_w": heating_loads,
        "cooling_load_series_w": cooling_loads,
        "month_index_series": months,
        "hourly_heating_energy_need_series_kwh": aggregation["hourly_heating_energy_need_series_kwh"],
        "hourly_cooling_energy_need_series_kwh": aggregation["hourly_cooling_energy_need_series_kwh"],
        "monthly_energy_needs": aggregation["monthly_energy_needs"],
        "annual_sensible_heating_energy_need_kwh": aggregation["annual_sensible_heating_energy_need_kwh"],
        "annual_sensible_cooling_energy_need_kwh": aggregation["annual_sensible_cooling_energy_need_kwh"],
        "postprocessing_validation": validation,
        "nested_hourly_load_control_summary": nested_summary,
        "annual_monthly_energy_need_postprocessing_complete": True,
        "clause_7_2_verified": False,
        "full_iso52016_hourly_model": False,
        "status": "hourly_energy_need_postprocessing_complete_without_clause_7_2_verification",
        "release_gate": "clause_7_2_verification_and_final_bestest_tolerance_policy_still_required",
    }


summarize_hourly_energy_need_postprocessing_6_5_4_2_6_5_15.__doc__ = _doc(
    "Summarize hourly sensible energy-need postprocessing from controlled hourly load outputs.",
    "Clause 6.5.4.2 annual/monthly hourly-output postprocessing and Clause 6.5.15 key monthly route",
    "ISO52016_PROC_6_5_4_2_6_5_15_ENERGY_NEED_POSTPROCESSING_SUMMARY",
    "Extract Phi_H/Phi_C load magnitudes, convert each hour to kWh, group by explicit month index, and sum to monthly and annual needs.",
    "dict[str, object]",
    "tests/test_hourly_energy_need_postprocessing.py::test_summarize_hourly_energy_need_postprocessing_from_signed_series",
    "summarize_hourly_energy_need_postprocessing_6_5_4_2_6_5_15({'signed_combined_load_series_w':[1000.0,-500.0],'month_index_series':[1,1],'time_interval_h':1.0})['annual_sensible_cooling_energy_need_kwh']",
    "0.5",
)


def write_hourly_energy_need_postprocessing_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    checked_summary = _as_mapping(summary, "summary")
    if not isinstance(file_stem, str) or not file_stem:
        raise ValueError("file_stem must be a non-empty string")
    target_dir = Path(output_dir)
    target_dir.mkdir(parents=True, exist_ok=True)
    json_path = target_dir / f"{file_stem}.json"
    md_path = target_dir / f"{file_stem}.md"
    json_path.write_text(json.dumps(checked_summary, indent=2, ensure_ascii=False), encoding="utf-8")
    validation = _as_mapping(checked_summary.get("postprocessing_validation", {}), "postprocessing_validation")
    md = [
        "# ISO 52016-1 Clause 6.5.4.2 / 6.5.15 hourly energy-need postprocessing report",
        "",
        f"Package version: `{checked_summary.get('package_version')}`",
        f"Time steps: `{checked_summary.get('time_step_count')}`",
        f"Source: `{checked_summary.get('source')}`",
        f"Annual sensible heating need: `{checked_summary.get('annual_sensible_heating_energy_need_kwh')}` kWh",
        f"Annual sensible cooling need: `{checked_summary.get('annual_sensible_cooling_energy_need_kwh')}` kWh",
        f"Validation status: `{validation.get('valid')}`",
        f"Status: `{checked_summary.get('status')}`",
        "",
        "This report does not claim Clause 7.2 BESTEST-style verification or legal compliance certification.",
    ]
    md_path.write_text("\n".join(md) + "\n", encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}


write_hourly_energy_need_postprocessing_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for hourly energy-need postprocessing.",
    "Clause 6.5.4.2 / 6.5.15 postprocessing report output",
    "ISO52016_PROC_6_5_4_2_6_5_15_ENERGY_NEED_POSTPROCESSING_REPORT_WRITER",
    "report_files = serialize(summary) as JSON and Markdown.",
    "dict[str, str]",
    "tests/test_hourly_energy_need_postprocessing.py::test_write_hourly_energy_need_postprocessing_report_files",
    "write_hourly_energy_need_postprocessing_report_files(summary, tmp_path, 'case')['json'].endswith('.json')",
    "True",
)
