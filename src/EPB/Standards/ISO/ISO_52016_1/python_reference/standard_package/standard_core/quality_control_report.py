"""Quality-control calculation-report helpers for ISO 52016-1 Clause 7.1."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping, Sequence

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"

_ALLOWED_REPORT_TYPES = {
    "energy_need_hourly",
    "energy_need_monthly",
    "internal_temperature",
    "design_load",
}

_COMMON_CALCULATION_REFERENCE_KEYS = [
    "standard_reference",
    "purpose",
    "building_description",
    "building_location",
    "method",
    "zone_partitioning",
    "input_data_justification",
]

_HOURLY_ENERGY_MONTHLY_ROW_KEYS = [
    "zone_id",
    "month_index",
    "mean_indoor_operative_temperature_c",
    "mean_indoor_air_temperature_c",
    "mean_outdoor_temperature_c",
    "mean_global_solar_radiation_horizontal_w_m2",
    "transmission_heat_transfer_kwh",
    "ventilation_heat_transfer_kwh",
    "internal_heat_gains_kwh",
    "solar_heat_gains_kwh",
    "heating_need_kwh",
    "cooling_need_kwh",
]

_MONTHLY_MODE_ROW_KEYS = [
    "zone_id",
    "month_index",
    "transmission_heat_transfer_kwh",
    "ventilation_heat_transfer_kwh",
    "internal_heat_gains_kwh",
    "solar_heat_gains_kwh",
]

_MONTHLY_HEATING_ROW_KEYS = _MONTHLY_MODE_ROW_KEYS + ["heating_need_kwh"]
_MONTHLY_COOLING_ROW_KEYS = _MONTHLY_MODE_ROW_KEYS + ["cooling_need_kwh"]

_WHOLE_BUILDING_RESULT_KEYS = ["annual_heating_need_kwh", "annual_cooling_need_kwh"]

_HOURLY_OUTPUT_AVAILABILITY_KEYS = [
    "outdoor_temperature",
    "global_solar_radiation",
    "internal_operative_temperature",
    "heating_cooling_load",
]

_INTERNAL_TEMPERATURE_INPUT_KEYS = [
    "climatic_data_description",
    "building_characteristics_description",
    "zone_volume_m3",
    "opaque_elements",
    "glazed_elements",
]

_INTERNAL_TEMPERATURE_OUTPUT_KEYS = [
    "ventilation_air_change_rate_series_available",
    "internal_source_heat_flow_series_available",
    "air_temperature_series_available",
    "mean_radiant_temperature_series_available",
    "predicted_temperatures_for_calculation_period_only",
]

_INTERNAL_TEMPERATURE_TIME_KEYS = [
    "local_clock_time_used",
    "climatic_time_convention_difference_reported",
]

_DESIGN_LOAD_KEYS = [
    "design_sensible_heating_load_w",
    "design_sensible_cooling_load_w",
]


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause71_quality_control_calculation_report.json"


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def _missing_keys(mapping: Mapping[str, Any], keys: Sequence[str], prefix: str) -> list[str]:
    return [f"{prefix}.{key}" for key in keys if key not in mapping]


def _missing_sequence_row_keys(value: Any, keys: Sequence[str], prefix: str) -> list[str]:
    if not isinstance(value, Sequence) or isinstance(value, (str, bytes)):
        return [prefix]
    missing: list[str] = []
    for index, row in enumerate(value):
        if not isinstance(row, Mapping):
            missing.append(f"{prefix}[{index}]")
            continue
        missing.extend(_missing_keys(row, keys, f"{prefix}[{index}]"))
    if len(value) == 0:
        missing.append(f"{prefix}[]")
    return missing


def _doc(summary: str, clause: str, equation_table: str, audit_id: str, mathematical_form: str, returns: str, tests: str, limitations: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: {clause}
        Annex: None
        Equation/Table: {equation_table}
        Audit ID: {audit_id}
        Normative status: normative reporting procedure

    Mathematical form:
        {mathematical_form}

    Parameters:
        report_data:
            Type: dict[str, object]
            Unit: mixed report metadata and calculation-result units
            Meaning: Explicit report input assembled by the caller from already calculated quantities and documented assumptions.
            Valid range: Must contain the required Clause 7.1 report fields for the selected report type.
            Source: Explicit user input, upstream audited helper outputs, or external documented calculation results.
        report_type:
            Type: str
            Unit: dimensionless
            Meaning: Report type selector when present; accepted values are energy_need_hourly, energy_need_monthly, internal_temperature, and design_load.
            Valid range: One of the accepted report type values.
            Source: Explicit input configuration.

    Returns:
        Type: dict[str, object]
        Unit: {returns}
        Meaning: Traceable Clause 7.1 reporting data, completeness status, or generated report file paths.

    Assumptions:
        - The helper assembles reporting/checklist structures only; it does not calculate heating, cooling, latent, or temperature results.
        - Input values have already been calculated by audited functions or documented external procedures.
        - The report is a technical traceability artifact and not legal certification.

    Sign convention:
        - Reported loads and needs preserve the sign convention of the upstream calculation block.
        - This module does not alter heating/cooling signs.

    Unit convention:
        - Report field names include units where numerical values are expected.
        - No implicit unit conversion is performed.

    Applicability:
        - Applies to ISO 52016-1 Clause 7.1 calculation-report quality-control support.
        - Intended for documenting selected implemented helper outputs and external explicitly supplied calculation results.

    Limitations:
        - {limitations}
        - Does not create the full ISO 52016-1 hourly or monthly model.
        - Does not implement Clause 7.2 verification cases.

    Raises:
        ValueError: If the selected report type is unknown or if report_data is not an object.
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


def load_quality_control_report_metadata() -> dict[str, Any]:
    return json.loads(_data_path().read_text(encoding="utf-8"))


load_quality_control_report_metadata.__doc__ = _doc(
    "Load short traceability metadata for ISO 52016-1 Clause 7.1 calculation-report requirements.",
    "7.1",
    "Calculation report procedure metadata",
    "ISO52016_PROC_7_1_METADATA",
    "Read-only metadata lookup; no thermal or moisture equation is evaluated.",
    "dimensionless metadata",
    "tests/test_quality_control_report.py::test_metadata_loads",
    "Metadata are concise paraphrases and do not reproduce copyrighted standard text.",
    "load_quality_control_report_metadata()['clause']",
    "'7.1'",
)


def get_clause71_report_requirements() -> dict[str, Any]:
    return load_quality_control_report_metadata()["report_requirements"]


get_clause71_report_requirements.__doc__ = _doc(
    "Return normalized report-requirement keys for Clause 7.1 report types.",
    "7.1.1 to 7.1.4",
    "Calculation report checklist",
    "ISO52016_PROC_7_1_REQUIREMENTS",
    "Data lookup only; report requirements are returned as key lists and short descriptions.",
    "dimensionless requirement metadata",
    "tests/test_quality_control_report.py::test_get_clause71_report_requirements",
    "The checklist does not decide whether a calculation itself is correct; it only checks report completeness against implemented key lists.",
    "get_clause71_report_requirements()['energy_need_hourly']['method']",
    "'hourly'",
)


def check_report_completeness_7_1(report_data: Mapping[str, Any], report_type: str) -> dict[str, Any]:
    data = _as_mapping(report_data, "report_data")
    if report_type not in _ALLOWED_REPORT_TYPES:
        raise ValueError(f"report_type must be one of {sorted(_ALLOWED_REPORT_TYPES)}")

    missing: list[str] = []
    calculation_reference = data.get("calculation_reference")
    if not isinstance(calculation_reference, Mapping):
        missing.append("calculation_reference")
    else:
        missing.extend(_missing_keys(calculation_reference, _COMMON_CALCULATION_REFERENCE_KEYS, "calculation_reference"))

    if report_type == "energy_need_hourly":
        missing.extend(_missing_sequence_row_keys(data.get("monthly_zone_results"), _HOURLY_ENERGY_MONTHLY_ROW_KEYS, "monthly_zone_results"))
        whole = data.get("whole_building_results")
        if not isinstance(whole, Mapping):
            missing.append("whole_building_results")
        else:
            missing.extend(_missing_keys(whole, _WHOLE_BUILDING_RESULT_KEYS, "whole_building_results"))
        hourly = data.get("hourly_output_availability")
        if not isinstance(hourly, Mapping):
            missing.append("hourly_output_availability")
        else:
            missing.extend(_missing_keys(hourly, _HOURLY_OUTPUT_AVAILABILITY_KEYS, "hourly_output_availability"))
    elif report_type == "energy_need_monthly":
        missing.extend(_missing_sequence_row_keys(data.get("monthly_heating_results"), _MONTHLY_HEATING_ROW_KEYS, "monthly_heating_results"))
        missing.extend(_missing_sequence_row_keys(data.get("monthly_cooling_results"), _MONTHLY_COOLING_ROW_KEYS, "monthly_cooling_results"))
        whole = data.get("whole_building_results")
        if not isinstance(whole, Mapping):
            missing.append("whole_building_results")
        else:
            missing.extend(_missing_keys(whole, _WHOLE_BUILDING_RESULT_KEYS, "whole_building_results"))
    elif report_type == "internal_temperature":
        input_data = data.get("input_data")
        if not isinstance(input_data, Mapping):
            missing.append("input_data")
        else:
            missing.extend(_missing_keys(input_data, _INTERNAL_TEMPERATURE_INPUT_KEYS, "input_data"))
        output_data = data.get("output_data")
        if not isinstance(output_data, Mapping):
            missing.append("output_data")
        else:
            missing.extend(_missing_keys(output_data, _INTERNAL_TEMPERATURE_OUTPUT_KEYS, "output_data"))
        time_convention = data.get("time_convention")
        if not isinstance(time_convention, Mapping):
            missing.append("time_convention")
        else:
            missing.extend(_missing_keys(time_convention, _INTERNAL_TEMPERATURE_TIME_KEYS, "time_convention"))
    elif report_type == "design_load":
        for key in ["hourly_method_reference", "climatic_data_specification", "deviations_from_energy_need_method"]:
            if key not in data:
                missing.append(key)
        design = data.get("design_load_results")
        if not isinstance(design, Mapping):
            missing.append("design_load_results")
        else:
            missing.extend(_missing_keys(design, _DESIGN_LOAD_KEYS, "design_load_results"))

    return {
        "report_type": report_type,
        "required_fields_checked": True,
        "passed": len(missing) == 0,
        "missing_fields": missing,
        "missing_field_count": len(missing),
    }


check_report_completeness_7_1.__doc__ = _doc(
    "Check whether a Clause 7.1 report input contains the required implemented checklist fields for one report type.",
    "7.1.1 to 7.1.4",
    "Calculation report completeness procedure",
    "ISO52016_PROC_7_1_COMPLETENESS_CHECK",
    "Missing-field list = required implemented checklist keys minus keys present in report_data.",
    "dimensionless completeness status",
    "tests/test_quality_control_report.py::test_hourly_energy_need_report_completeness_passes",
    "The checklist is intentionally structural; it does not judge numerical plausibility, accuracy, or compliance with national reporting forms.",
    "check_report_completeness_7_1({'calculation_reference': {}}, 'energy_need_hourly')['passed']",
    "False",
)


def build_energy_need_calculation_report_7_1_2(report_data: Mapping[str, Any]) -> dict[str, Any]:
    data = dict(_as_mapping(report_data, "report_data"))
    report_type = data.get("report_type", "energy_need_hourly")
    if report_type not in {"energy_need_hourly", "energy_need_monthly"}:
        raise ValueError("energy-need report_type must be energy_need_hourly or energy_need_monthly")
    completeness = check_report_completeness_7_1(data, report_type)
    return {
        "audit_id": "ISO52016_PROC_7_1_2_ENERGY_NEED_REPORT",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "clause": "7.1.2",
        "report_type": report_type,
        "report_purpose": "trace input, assumptions, chosen method, and energy-need results",
        "report_data": data,
        "completeness": completeness,
    }


build_energy_need_calculation_report_7_1_2.__doc__ = _doc(
    "Build a traceable Clause 7.1.2 energy-need calculation report structure from explicit report data.",
    "7.1.2",
    "Energy need calculation report procedure",
    "ISO52016_PROC_7_1_2_ENERGY_NEED_REPORT",
    "Assemble calculation-reference, method, monthly zone result, whole-building result, and hourly-output availability fields.",
    "mixed report fields",
    "tests/test_quality_control_report.py::test_build_hourly_energy_need_report",
    "Does not generate the monthly or hourly energy-need values; values must come from upstream audited or external documented calculations.",
    "build_energy_need_calculation_report_7_1_2({'report_type': 'energy_need_hourly'})['clause']",
    "'7.1.2'",
)


def build_internal_temperature_calculation_report_7_1_3(report_data: Mapping[str, Any]) -> dict[str, Any]:
    data = dict(_as_mapping(report_data, "report_data"))
    data["report_type"] = "internal_temperature"
    completeness = check_report_completeness_7_1(data, "internal_temperature")
    return {
        "audit_id": "ISO52016_PROC_7_1_3_INTERNAL_TEMPERATURE_REPORT",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "clause": "7.1.3",
        "report_type": "internal_temperature",
        "report_purpose": "trace input, time convention, and internal-temperature output availability",
        "report_data": data,
        "completeness": completeness,
    }


build_internal_temperature_calculation_report_7_1_3.__doc__ = _doc(
    "Build a traceable Clause 7.1.3 internal-temperature calculation report structure.",
    "7.1.3",
    "Internal temperature calculation report procedure",
    "ISO52016_PROC_7_1_3_INTERNAL_TEMPERATURE_REPORT",
    "Assemble climatic/building/element input descriptors, time-convention descriptors, and temperature-output availability fields.",
    "mixed report fields",
    "tests/test_quality_control_report.py::test_internal_temperature_report_detects_missing_time_convention",
    "Does not calculate air temperature, mean radiant temperature, or operative temperature.",
    "build_internal_temperature_calculation_report_7_1_3({})['report_type']",
    "'internal_temperature'",
)


def build_design_load_calculation_report_7_1_4(report_data: Mapping[str, Any]) -> dict[str, Any]:
    data = dict(_as_mapping(report_data, "report_data"))
    data["report_type"] = "design_load"
    completeness = check_report_completeness_7_1(data, "design_load")
    return {
        "audit_id": "ISO52016_PROC_7_1_4_DESIGN_LOAD_REPORT",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "clause": "7.1.4",
        "report_type": "design_load",
        "report_purpose": "trace hourly-method report basis, climate/deviation specifications, and design loads",
        "report_data": data,
        "completeness": completeness,
    }


build_design_load_calculation_report_7_1_4.__doc__ = _doc(
    "Build a traceable Clause 7.1.4 design heating/cooling load calculation report structure.",
    "7.1.4",
    "Design heating and cooling load calculation report procedure",
    "ISO52016_PROC_7_1_4_DESIGN_LOAD_REPORT",
    "Assemble hourly-method reference, design climatic data specification, deviations, and design load result fields.",
    "mixed report fields",
    "tests/test_quality_control_report.py::test_design_load_report_completeness_passes",
    "Does not calculate design heating or cooling loads; values are reported only when explicitly supplied.",
    "build_design_load_calculation_report_7_1_4({'design_load_results': {}})['clause']",
    "'7.1.4'",
)


def summarize_quality_control_calculation_report_7_1(report_data: Mapping[str, Any]) -> dict[str, Any]:
    data = _as_mapping(report_data, "report_data")
    report_type = data.get("report_type")
    if report_type not in _ALLOWED_REPORT_TYPES:
        raise ValueError(f"report_type must be one of {sorted(_ALLOWED_REPORT_TYPES)}")
    if report_type in {"energy_need_hourly", "energy_need_monthly"}:
        report = build_energy_need_calculation_report_7_1_2(data)
    elif report_type == "internal_temperature":
        report = build_internal_temperature_calculation_report_7_1_3(data)
    else:
        report = build_design_load_calculation_report_7_1_4(data)
    return {
        "audit_id": "ISO52016_PROC_7_1_QUALITY_CONTROL_CALCULATION_REPORT",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "clause": "7.1",
        "selected_report_type": report_type,
        "metadata": get_clause71_report_requirements().get(report_type, {}),
        "report": report,
        "complete": report["completeness"]["passed"],
        "missing_field_count": report["completeness"]["missing_field_count"],
        "status": "complete_report_structure" if report["completeness"]["passed"] else "incomplete_report_structure",
    }


summarize_quality_control_calculation_report_7_1.__doc__ = _doc(
    "Build the selected Clause 7.1 quality-control calculation-report structure and completeness summary.",
    "7.1",
    "Calculation report wrapper procedure",
    "ISO52016_PROC_7_1_QUALITY_CONTROL_CALCULATION_REPORT",
    "Dispatch by report_type to the implemented Clause 7.1.2, 7.1.3, or 7.1.4 report builder and expose completeness status.",
    "mixed report fields and completeness status",
    "tests/test_quality_control_report.py::test_summarize_quality_control_report_dispatches_hourly_energy_need",
    "Only one selected report type is generated per call; combined multi-report projects should call this wrapper separately for each report type.",
    "summarize_quality_control_calculation_report_7_1({'report_type': 'energy_need_hourly'})['clause']",
    "'7.1'",
)


def write_quality_control_report_files(report: Mapping[str, Any], reports_dir_path: str | Path, file_stem: str = "quality_control_calculation_report_clause_7_1") -> dict[str, str]:
    report_mapping = _as_mapping(report, "report")
    reports_dir = Path(reports_dir_path)
    reports_dir.mkdir(parents=True, exist_ok=True)
    json_path = reports_dir / f"{file_stem}.json"
    md_path = reports_dir / f"{file_stem}.md"
    json_path.write_text(json.dumps(report_mapping, indent=2, ensure_ascii=False), encoding="utf-8")
    selected = report_mapping.get("selected_report_type", report_mapping.get("report_type", "unknown"))
    complete = report_mapping.get("complete", report_mapping.get("completeness", {}).get("passed", False))
    missing = report_mapping.get("report", {}).get("completeness", {}).get("missing_fields", [])
    if not isinstance(missing, list):
        missing = []
    missing_lines = "\n".join(f"- `{item}`" for item in missing) if missing else "- none"
    md_path.write_text(
        "# Quality-control calculation report — ISO 52016-1 Clause 7.1\n\n"
        f"Selected report type: `{selected}`\n\n"
        f"Complete implemented report structure: `{complete}`\n\n"
        "## Missing implemented checklist fields\n\n"
        f"{missing_lines}\n\n"
        "This report is a traceability/checklist artifact. It does not certify full ISO 52016-1 compliance and does not calculate the thermal model.\n",
        encoding="utf-8",
    )
    return {"json_report_path": str(json_path), "markdown_report_path": str(md_path)}


write_quality_control_report_files.__doc__ = _doc(
    "Write a Clause 7.1 quality-control calculation report to JSON and Markdown files.",
    "7.1",
    "Calculation report file writer",
    "ISO52016_PROC_7_1_REPORT_FILE_WRITER",
    "Serialize the report dictionary and write a short human-readable completeness report.",
    "local filesystem paths",
    "tests/test_quality_control_report.py::test_write_quality_control_report_files",
    "The Markdown report is a concise checklist artifact and intentionally does not reproduce standard text.",
    "write_quality_control_report_files({'selected_report_type': 'energy_need_hourly'}, 'reports')['json_report_path'].endswith('.json')",
    "True",
)
