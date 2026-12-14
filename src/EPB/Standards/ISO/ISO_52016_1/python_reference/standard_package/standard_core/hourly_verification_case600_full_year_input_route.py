"""Clause 7.2 case 600 full-year hourly input-route utilities for ISO 52016-1."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping, Sequence

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.66_clause_7_2_case_600_full_year_hourly_input_route"
CASE_ID = "600"
FULL_YEAR_HOURS = 8760
NON_LEAP_MONTH_DAYS = [31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31]


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause72_case600_full_year_hourly_input_route.json"


def _doc(summary: str, audit_id: str, mathematical_form: str, returns: str, tests: str, limitations: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.2.2 to 7.2.4, linked to Clauses 6.5.4, 6.5.5, 6.5.6, and 6.5.15
        Annex: None
        Equation/Table: Tables 22-34 input/reference route; Table 26 climate route; Tables 28-34 output comparison route
        Audit ID: {audit_id}
        Normative status: normative verification input-route scaffold / validation data adapter

    Mathematical form:
        {mathematical_form}

    Parameters:
        input_data:
            Type: dict[str, object]
            Unit: mixed explicit units
            Meaning: Case 600 full-year hourly input-route object containing weather, solar, calendar, element mapping, and readiness metadata.
            Valid range: Explicit 8760-hour arrays for full-year fields; no hidden weather or national choices are inferred.
            Source: Clause 7.2 verification input package or caller.
        field_name:
            Type: str
            Unit: field identifier
            Meaning: Name of the full-year hourly series to inspect or slice.
            Valid range: One of the required scalar or element-indexed hourly fields.
            Source: caller.
        day_label:
            Type: str
            Unit: identifier
            Meaning: Verification day label for hourly-output extraction.
            Valid range: january_4 or july_27.
            Source: Clause 7.2 reporting route.
        element_id:
            Type: str | None
            Unit: identifier
            Meaning: Element identifier for element-indexed solar irradiance series.
            Valid range: Present in the corresponding element-indexed mapping when required.
            Source: caller.
        readiness_flags:
            Type: dict[str, bool]
            Unit: dimensionless
            Meaning: Explicit release-gate flags for deciding whether the route is ready for solver execution.
            Valid range: Boolean values; missing flags are treated as false.
            Source: project validation workflow.
        output_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Directory for generated report files.
            Valid range: Writable directory path.
            Source: caller.
        file_stem:
            Type: str
            Unit: filename stem
            Meaning: Stem used for generated JSON and Markdown reports.
            Valid range: Non-empty filename-compatible string.
            Source: caller.
        summary:
            Type: dict[str, object]
            Unit: mixed summary data
            Meaning: Summary returned by summarize_clause72_case600_full_year_hourly_input_route.
            Valid range: Mapping returned by this module.
            Source: this module.

    Returns:
        Type: {returns}
        Unit: mixed dimensionless metadata, °C, W/m², degrees, or filesystem paths
        Meaning: Full-year hourly input-route metadata, validation diagnostics, extracted verification-day arrays, readiness status, or report paths.

    Assumptions:
        - Case 600 uses a non-leap 8760-hour year unless an explicit alternative route is added later.
        - This module validates availability and indexing of hourly input data; it does not synthesize missing weather or solar data.
        - The caller remains responsible for deriving tilted-plane solar input according to the relevant EPB climate/solar preprocessing route.
        - Month indices are explicit and one-based.

    Sign convention:
        - Solar irradiance values are non-negative incident irradiance terms.
        - Solar azimuth convention is retained from the package input route and is not transformed silently.
        - This input-route module does not calculate heating/cooling load signs.

    Unit convention:
        - External air temperature is °C.
        - Direct and diffuse solar irradiance are W/m².
        - Solar altitude and azimuth angles are degrees.
        - Time step is h.

    Applicability:
        - Applies only to preparing Clause 7.2 case 600 full-year hourly input for subsequent solver execution.
        - Does not apply to final verification of cases 640, 900, 940, 600FF, or 900FF.

    Limitations:
        - {limitations}
        - Final Clause 7.2 verification remains blocked until case 600 and the remaining five cases are executed and compared with explicit tolerances.

    Raises:
        ValueError: If requested fields, day labels, element identifiers, report inputs, or generated smoke inputs are invalid.
        OSError: If report writing fails for filesystem reasons.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - clause_7_2_case_600_full_year_hourly_input_route_only

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def _as_sequence(value: Any, name: str) -> Sequence[Any]:
    if not isinstance(value, Sequence) or isinstance(value, (str, bytes, bytearray)):
        raise ValueError(f"{name} must be a sequence")
    return value


def _finite_number(value: Any) -> bool:
    return isinstance(value, (int, float)) and not isinstance(value, bool)


def _series_errors(series: Any, name: str, expected_length: int = FULL_YEAR_HOURS, non_negative: bool = False) -> list[str]:
    errors: list[str] = []
    if not isinstance(series, Sequence) or isinstance(series, (str, bytes, bytearray)):
        return [f"{name} must be a sequence"]
    if len(series) != expected_length:
        errors.append(f"{name} length must be {expected_length}, got {len(series)}")
    for index, value in enumerate(series[: min(len(series), expected_length)]):
        if not _finite_number(value):
            errors.append(f"{name}[{index}] must be numeric")
            break
        if non_negative and float(value) < 0:
            errors.append(f"{name}[{index}] must be non-negative")
            break
    return errors


def _series_by_element_errors(value: Any, name: str, expected_element_ids: Sequence[str]) -> list[str]:
    errors: list[str] = []
    if not isinstance(value, Mapping):
        return [f"{name} must be an object keyed by element_id"]
    missing = [element_id for element_id in expected_element_ids if element_id not in value]
    if missing:
        errors.append(f"{name} missing element ids: {missing}")
    for element_id, series in value.items():
        errors.extend(_series_errors(series, f"{name}.{element_id}", non_negative=True))
    return errors


def load_clause72_case600_full_year_hourly_input_route_metadata() -> dict[str, Any]:
    return json.loads(_data_path().read_text(encoding="utf-8"))


load_clause72_case600_full_year_hourly_input_route_metadata.__doc__ = _doc(
    "Load metadata for the Clause 7.2 case 600 full-year hourly input route.",
    "ISO52016_PROC_7_2_CASE600_FULL_YEAR_INPUT_ROUTE_METADATA",
    "metadata = JSON(data/clause72_case600_full_year_hourly_input_route.json).",
    "dict[str, object] metadata",
    "tests/test_hourly_verification_case600_full_year_input_route.py::test_metadata_loads",
    "Metadata loading does not imply that full-year hourly data are present.",
    "load_clause72_case600_full_year_hourly_input_route_metadata()['case_identifier']",
    "'600'",
)


def get_case600_required_full_year_hourly_fields_7_2() -> dict[str, Any]:
    metadata = load_clause72_case600_full_year_hourly_input_route_metadata()
    return dict(metadata["required_full_year_hourly_fields"])


get_case600_required_full_year_hourly_fields_7_2.__doc__ = _doc(
    "Return the required scalar and element-indexed full-year hourly fields for case 600.",
    "ISO52016_PROC_7_2_CASE600_REQUIRED_FULL_YEAR_FIELDS",
    "required_fields = scalar_hourly_fields + element_indexed_hourly_fields + calendar_fields.",
    "dict[str, object] required field metadata",
    "tests/test_hourly_verification_case600_full_year_input_route.py::test_required_fields_include_climate_and_solar_route",
    "The list identifies the route requirements but does not provide missing weather or solar data.",
    "'external_air_temperature_c' in get_case600_required_full_year_hourly_fields_7_2()['scalar_hourly_fields']",
    "True",
)


def get_case600_verification_day_hour_indices_7_2(day_label: str) -> dict[str, int]:
    if day_label not in {"january_4", "july_27"}:
        raise ValueError("day_label must be 'january_4' or 'july_27'")
    if day_label == "january_4":
        day_of_year_one_based = 4
    else:
        day_of_year_one_based = sum(NON_LEAP_MONTH_DAYS[:6]) + 27
    start = (day_of_year_one_based - 1) * 24
    return {"day_label": day_label, "day_of_year_one_based": day_of_year_one_based, "start_hour_index_zero_based": start, "end_hour_index_exclusive": start + 24}


get_case600_verification_day_hour_indices_7_2.__doc__ = _doc(
    "Return zero-based full-year slice indices for the Clause 7.2 reporting days January 4 and July 27.",
    "ISO52016_PROC_7_2_CASE600_VERIFICATION_DAY_INDICES",
    "start = (day_of_year - 1) × 24; end = start + 24.",
    "dict[str, int] day-index metadata",
    "tests/test_hourly_verification_case600_full_year_input_route.py::test_verification_day_indices",
    "Only January 4 and July 27 are routed in this release.",
    "get_case600_verification_day_hour_indices_7_2('january_4')['start_hour_index_zero_based']",
    "72",
)


def validate_case600_full_year_hourly_input_route_7_2(input_data: Mapping[str, Any]) -> dict[str, Any]:
    data = _as_mapping(input_data, "input_data")
    errors: list[str] = []
    warnings: list[str] = []
    if data.get("case_id") != CASE_ID:
        errors.append("case_id must be '600'")
    hours = data.get("hours_per_year", FULL_YEAR_HOURS)
    if hours != FULL_YEAR_HOURS:
        errors.append("hours_per_year must be 8760 for the current non-leap case 600 route")
    time_step_h = data.get("time_step_h", 1.0)
    if not _finite_number(time_step_h) or float(time_step_h) <= 0:
        errors.append("time_step_h must be a positive number")
    elif abs(float(time_step_h) - 1.0) > 1e-12:
        errors.append("time_step_h must be 1.0 h for the current Clause 7.2 hourly route")
    element_ids = data.get("element_ids", [])
    if not isinstance(element_ids, Sequence) or isinstance(element_ids, (str, bytes, bytearray)) or not element_ids:
        errors.append("element_ids must be a non-empty sequence")
        element_ids = []
    else:
        element_ids = [str(item) for item in element_ids]
    for field in ["external_air_temperature_c", "solar_altitude_angle_deg", "solar_azimuth_angle_deg"]:
        if field not in data:
            errors.append(f"missing required scalar hourly field: {field}")
        else:
            errors.extend(_series_errors(data[field], field))
    if "month_index_series" not in data:
        errors.append("missing required calendar field: month_index_series")
    else:
        month_errors = _series_errors(data["month_index_series"], "month_index_series")
        errors.extend(month_errors)
        if not month_errors:
            invalid_months = [value for value in data["month_index_series"] if int(value) != value or not 1 <= int(value) <= 12]
            if invalid_months:
                errors.append("month_index_series values must be integer month numbers 1..12")
    for field in ["direct_solar_irradiance_by_element_w_m2", "diffuse_solar_irradiance_by_element_w_m2"]:
        if field not in data:
            errors.append(f"missing required element-indexed hourly field: {field}")
        else:
            errors.extend(_series_by_element_errors(data[field], field, element_ids))
    if data.get("source") is None:
        warnings.append("source is not documented")
    full_year_fields_present = not any(message.startswith("missing required") for message in errors)
    return {
        "audit_id": "ISO52016_PROC_7_2_CASE600_FULL_YEAR_INPUT_VALIDATE",
        "case_identifier": str(data.get("case_id", "")),
        "hours_expected": FULL_YEAR_HOURS,
        "time_step_h": time_step_h,
        "element_ids": list(element_ids),
        "full_year_fields_present": full_year_fields_present,
        "is_valid": len(errors) == 0,
        "errors": errors,
        "warnings": warnings,
    }


validate_case600_full_year_hourly_input_route_7_2.__doc__ = _doc(
    "Validate that the case 600 full-year hourly input route contains explicit 8760-hour climate, solar, and calendar series.",
    "ISO52016_PROC_7_2_CASE600_FULL_YEAR_INPUT_VALIDATE",
    "valid = all(required hourly arrays have length 8760 and required element-id mappings are present).",
    "dict[str, object] validation diagnostics",
    "tests/test_hourly_verification_case600_full_year_input_route.py::test_validate_smoke_full_year_input",
    "The validator checks structure and units route, not physical correctness of the weather file.",
    "validate_case600_full_year_hourly_input_route_7_2({'case_id':'600'})['is_valid']",
    "False",
)


def build_case600_full_year_hourly_input_manifest_7_2(input_data: Mapping[str, Any]) -> dict[str, Any]:
    data = _as_mapping(input_data, "input_data")
    validation = validate_case600_full_year_hourly_input_route_7_2(data)
    fields = get_case600_required_full_year_hourly_fields_7_2()
    return {
        "audit_id": "ISO52016_PROC_7_2_CASE600_FULL_YEAR_INPUT_MANIFEST",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "package_version": PACKAGE_VERSION,
        "case_identifier": CASE_ID,
        "source": data.get("source", "not_documented"),
        "required_full_year_hourly_fields": fields,
        "validation": validation,
        "verification_day_indices": {
            "january_4": get_case600_verification_day_hour_indices_7_2("january_4"),
            "july_27": get_case600_verification_day_hour_indices_7_2("july_27"),
        },
        "route_status": "valid_input_route" if validation["is_valid"] else "blocked_input_route",
    }


build_case600_full_year_hourly_input_manifest_7_2.__doc__ = _doc(
    "Build the Clause 7.2 case 600 full-year hourly input manifest with validation and verification-day index metadata.",
    "ISO52016_PROC_7_2_CASE600_FULL_YEAR_INPUT_MANIFEST",
    "manifest = required_fields + validation + verification_day_indices.",
    "dict[str, object] input manifest",
    "tests/test_hourly_verification_case600_full_year_input_route.py::test_manifest_for_blocked_minimal_input",
    "A valid manifest is an input-route milestone only and not a solver execution result.",
    "build_case600_full_year_hourly_input_manifest_7_2({'case_id':'600'})['route_status']",
    "'blocked_input_route'",
)


def extract_case600_hourly_slice_7_2(input_data: Mapping[str, Any], field_name: str, day_label: str, element_id: str | None = None) -> list[float]:
    data = _as_mapping(input_data, "input_data")
    indices = get_case600_verification_day_hour_indices_7_2(day_label)
    if field_name in {"direct_solar_irradiance_by_element_w_m2", "diffuse_solar_irradiance_by_element_w_m2"}:
        if not element_id:
            raise ValueError("element_id is required for element-indexed solar fields")
        mapping = _as_mapping(data.get(field_name), field_name)
        series = _as_sequence(mapping.get(element_id), f"{field_name}.{element_id}")
    else:
        series = _as_sequence(data.get(field_name), field_name)
    start = indices["start_hour_index_zero_based"]
    end = indices["end_hour_index_exclusive"]
    if len(series) < end:
        raise ValueError(f"{field_name} must contain at least {end} values to extract {day_label}")
    return [float(value) for value in series[start:end]]


extract_case600_hourly_slice_7_2.__doc__ = _doc(
    "Extract a 24-hour January 4 or July 27 series from a case 600 full-year hourly input field.",
    "ISO52016_PROC_7_2_CASE600_EXTRACT_VERIFICATION_DAY_SLICE",
    "slice = full_year_series[start_hour:end_hour].",
    "list[float] 24 hourly values",
    "tests/test_hourly_verification_case600_full_year_input_route.py::test_extract_january_4_and_july_27_slices",
    "The function slices explicit input arrays only and does not infer missing days or interpolate data.",
    "len(extract_case600_hourly_slice_7_2(case600_full_year_hourly_input_route_smoke_input_7_2(), 'external_air_temperature_c', 'january_4'))",
    "24",
)


def assess_case600_full_year_input_route_readiness_7_2(manifest: Mapping[str, Any], readiness_flags: Mapping[str, Any] | None = None) -> dict[str, Any]:
    manifest_data = _as_mapping(manifest, "manifest")
    validation = _as_mapping(manifest_data.get("validation", {}), "manifest.validation")
    flags = dict(readiness_flags or {})
    required_flags = [
        "full_year_hourly_weather_available",
        "full_year_hourly_solar_available",
        "calendar_indexing_confirmed",
        "case600_geometry_and_construction_inputs_available",
        "solver_input_adapter_connected",
    ]
    blockers: list[str] = []
    if validation.get("is_valid") is not True:
        blockers.append("case 600 full-year hourly input route is not structurally valid")
    for flag in required_flags:
        if flags.get(flag) is not True:
            blockers.append(f"readiness flag is false or missing: {flag}")
    ready = len(blockers) == 0
    return {
        "audit_id": "ISO52016_PROC_7_2_CASE600_FULL_YEAR_INPUT_READINESS",
        "case_identifier": CASE_ID,
        "case600_full_year_hourly_input_route_ready": ready,
        "full_clause72_verification_passed": False,
        "required_readiness_flags": required_flags,
        "readiness_flags": flags,
        "release_blockers": blockers,
        "status": "ready_for_case600_solver_execution" if ready else "blocked_before_case600_solver_execution",
    }


assess_case600_full_year_input_route_readiness_7_2.__doc__ = _doc(
    "Assess whether the case 600 full-year hourly input route is ready to feed the package solver.",
    "ISO52016_PROC_7_2_CASE600_FULL_YEAR_INPUT_READINESS",
    "ready = manifest.validation.is_valid and all(required_readiness_flags).",
    "dict[str, object] readiness assessment",
    "tests/test_hourly_verification_case600_full_year_input_route.py::test_readiness_requires_explicit_flags",
    "Ready-for-case-600 execution is not the same as full Clause 7.2 verification.",
    "assess_case600_full_year_input_route_readiness_7_2({'validation': {'is_valid': False}})['case600_full_year_hourly_input_route_ready']",
    "False",
)


def summarize_clause72_case600_full_year_hourly_input_route(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    data = dict(input_data or {})
    metadata = load_clause72_case600_full_year_hourly_input_route_metadata()
    manifest = build_case600_full_year_hourly_input_manifest_7_2(data)
    readiness = assess_case600_full_year_input_route_readiness_7_2(manifest, data.get("readiness_flags", {}))
    day_slice_status: dict[str, Any] = {}
    for day_label in ["january_4", "july_27"]:
        try:
            day_slice_status[day_label] = {
                "external_air_temperature_values": len(extract_case600_hourly_slice_7_2(data, "external_air_temperature_c", day_label)),
                "status": "available",
            }
        except (ValueError, TypeError) as exc:
            day_slice_status[day_label] = {"status": "blocked", "reason": str(exc)}
    return {
        "audit_id": "ISO52016_PROC_7_2_CASE600_FULL_YEAR_INPUT_SUMMARY",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "package_version": PACKAGE_VERSION,
        "case_identifier": CASE_ID,
        "metadata": metadata,
        "manifest": manifest,
        "verification_day_slice_status": day_slice_status,
        "readiness": readiness,
        "case600_input_route_ready": readiness["case600_full_year_hourly_input_route_ready"],
        "verification_passed": False,
        "status": readiness["status"],
    }


summarize_clause72_case600_full_year_hourly_input_route.__doc__ = _doc(
    "Summarize the Clause 7.2 case 600 full-year hourly input route, validation diagnostics, verification-day slices, and release gates.",
    "ISO52016_PROC_7_2_CASE600_FULL_YEAR_INPUT_SUMMARY",
    "summary = metadata + manifest + day_slice_status + readiness.",
    "dict[str, object] summary",
    "tests/test_hourly_verification_case600_full_year_input_route.py::test_summary_for_smoke_input_is_ready_when_flags_are_true",
    "The summary is an input-route report only and does not execute or validate the solver.",
    "summarize_clause72_case600_full_year_hourly_input_route({})['verification_passed']",
    "False",
)


def case600_full_year_hourly_input_route_smoke_input_7_2() -> dict[str, Any]:
    month_index_series: list[int] = []
    for month, days in enumerate(NON_LEAP_MONTH_DAYS, start=1):
        month_index_series.extend([month] * days * 24)
    if len(month_index_series) != FULL_YEAR_HOURS:
        raise ValueError("generated month index series is not 8760 hours")
    element_ids = ["south_window", "opaque_wall"]
    zero = [0.0] * FULL_YEAR_HOURS
    return {
        "case_id": CASE_ID,
        "hours_per_year": FULL_YEAR_HOURS,
        "time_step_h": 1.0,
        "zone_id": "case600_zone",
        "element_ids": element_ids,
        "month_index_series": month_index_series,
        "external_air_temperature_c": [10.0] * FULL_YEAR_HOURS,
        "solar_altitude_angle_deg": [30.0] * FULL_YEAR_HOURS,
        "solar_azimuth_angle_deg": [0.0] * FULL_YEAR_HOURS,
        "direct_solar_irradiance_by_element_w_m2": {element_id: list(zero) for element_id in element_ids},
        "diffuse_solar_irradiance_by_element_w_m2": {element_id: list(zero) for element_id in element_ids},
        "source": "synthetic_structure_smoke_input_not_clause72_weather_file",
        "readiness_flags": {
            "full_year_hourly_weather_available": True,
            "full_year_hourly_solar_available": True,
            "calendar_indexing_confirmed": True,
            "case600_geometry_and_construction_inputs_available": True,
            "solver_input_adapter_connected": True,
        },
    }


case600_full_year_hourly_input_route_smoke_input_7_2.__doc__ = _doc(
    "Return a synthetic 8760-hour case 600 input-route object for structural tests only.",
    "ISO52016_PROC_7_2_CASE600_FULL_YEAR_INPUT_SMOKE",
    "smoke_input = constant 8760-hour arrays + explicit readiness flags.",
    "dict[str, object] synthetic smoke input",
    "tests/test_hourly_verification_case600_full_year_input_route.py::test_smoke_input_is_structurally_valid_not_reference_weather",
    "This function deliberately does not provide the real Clause 7.2 verification weather/solar file.",
    "case600_full_year_hourly_input_route_smoke_input_7_2()['hours_per_year']",
    "8760",
)


def write_case600_full_year_input_route_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    payload = dict(_as_mapping(summary, "summary"))
    if not isinstance(file_stem, str) or not file_stem:
        raise ValueError("file_stem must be a non-empty string")
    target_dir = Path(output_dir)
    target_dir.mkdir(parents=True, exist_ok=True)
    json_path = target_dir / f"{file_stem}.json"
    md_path = target_dir / f"{file_stem}.md"
    json_path.write_text(json.dumps(payload, indent=2, ensure_ascii=False), encoding="utf-8")
    readiness = _as_mapping(payload.get("readiness", {}), "summary.readiness")
    md = [
        "# ISO 52016-1 Clause 7.2 case 600 full-year hourly input-route report",
        "",
        f"Package version: `{payload.get('package_version')}`",
        f"Case identifier: `{payload.get('case_identifier')}`",
        f"Input route ready for case 600 solver execution: `{readiness.get('case600_full_year_hourly_input_route_ready')}`",
        f"Full Clause 7.2 verification passed: `{readiness.get('full_clause72_verification_passed')}`",
        f"Status: `{payload.get('status')}`",
        "",
        "Release blockers:",
    ]
    blockers = readiness.get("release_blockers", [])
    if blockers:
        md.extend(f"- {item}" for item in blockers)
    else:
        md.append("- none for this input-route layer; solver execution and all-six-case verification remain separate release gates")
    md.append("")
    md.append("This report validates an input route only. It is not final Clause 7.2 verification and not legal compliance certification.")
    md_path.write_text("\n".join(md) + "\n", encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}


write_case600_full_year_input_route_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for the Clause 7.2 case 600 full-year hourly input-route summary.",
    "ISO52016_PROC_7_2_WRITE_CASE600_FULL_YEAR_INPUT_ROUTE_REPORT",
    "report_files = serialize(summary) as JSON and Markdown.",
    "dict[str, str] filesystem paths",
    "tests/test_hourly_verification_case600_full_year_input_route.py::test_write_report_files",
    "Markdown output reports input-route readiness only and not final verification.",
    "write_case600_full_year_input_route_report_files({'package_version':'x','case_identifier':'600'}, '.', 'tmp')['json'].endswith('.json')",
    "True",
)
