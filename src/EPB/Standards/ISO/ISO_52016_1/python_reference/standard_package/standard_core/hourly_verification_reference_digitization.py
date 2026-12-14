"""Digitized Clause 7.2 verification input and reference tables for ISO 52016-1."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping, Sequence

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
_VALID_CASE_IDS = {"600", "640", "900", "940", "600FF", "900FF"}
_CONTROLLED_CASE_IDS = {"600", "640", "900", "940"}
_FREE_FLOATING_CASE_IDS = {"600FF", "900FF"}


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause72_reference_tables_23_26_28_34_digitization.json"


def _doc(summary: str, equation_table: str, audit_id: str, mathematical_form: str, returns: str, tests: str, limitations: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.2.2 to 7.2.4
        Annex: None
        Equation/Table: {equation_table}
        Audit ID: {audit_id}
        Normative status: normative verification procedure / validation-reference data

    Mathematical form:
        {mathematical_form}

    Parameters:
        table_number:
            Type: str
            Unit: dimensionless
            Meaning: Clause 7.2 table identifier.
            Valid range: 23, 24, 25, 26, 28, 29, 30, 31, 32, 33, or 34.
            Source: ISO 52016-1 Clause 7.2.
        case_identifier:
            Type: str
            Unit: dimensionless
            Meaning: Verification case identifier.
            Valid range: 600, 640, 900, 940, 600FF, or 900FF.
            Source: ISO 52016-1 Table 27.
        metric_id:
            Type: str
            Unit: dimensionless
            Meaning: Reference-output metric identifier.
            Valid range: Implemented metric keys returned by this module.
            Source: Digitized Tables 28-34.
        input_data:
            Type: dict[str, object]
            Unit: mixed explicit units
            Meaning: Optional caller-supplied comparison and report settings.
            Valid range: Must use explicitly declared units and case identifiers.
            Source: User input or upstream audited solver output.

    Returns:
        Type: dict[str, object]
        Unit: {returns}
        Meaning: Digitized verification input/reference data, selected case reference data, comparison rows, readiness status, or report paths.

    Assumptions:
        - The module stores numerical verification data and concise metadata only; surrounding copyrighted prose is not reproduced.
        - Table 26 is monthly climate/solar data; full hourly spreadsheet data remain an external reference.
        - Table 33 values are represented as signed hourly sensible load values in W, with daily heating/cooling totals converted to kWh where provided.

    Sign convention:
        - Heating loads and needs are positive.
        - Cooling loads in Table 33 are represented as negative signed loads.
        - Comparison errors are calculated as calculated_value - reference_value.

    Unit convention:
        - Units are explicit in field names: kWh, W, °C, m, m², m³, W/(m²·K), W/(m·K), m²·K/W, J/(m²·K), kg/m³, J/(kg·K).
        - No unit conversion is performed except explicit daily W-to-kWh interpretation where Table 33 daily totals are stored as kWh.

    Applicability:
        - Applies to ISO 52016-1 Clause 7.2 verification data preparation and reference comparison.
        - Intended for later end-to-end verification of the implemented hourly method.

    Limitations:
        - {limitations}
        - Does not execute the hourly solver and does not by itself prove Clause 7.2 verification.

    Raises:
        ValueError: If an unknown case, table, metric, month, orientation, or malformed comparison input is supplied.
        OSError: If report writing fails for filesystem reasons.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - clause_7_2_digitized_reference_tables_only

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def _case_id(case_identifier: str) -> str:
    case_id = str(case_identifier)
    if case_id not in _VALID_CASE_IDS:
        raise ValueError(f"case_identifier must be one of {sorted(_VALID_CASE_IDS)}")
    return case_id


def _month_index(month_index: int) -> int:
    if not isinstance(month_index, int) or isinstance(month_index, bool) or not 1 <= month_index <= 12:
        raise ValueError("month_index must be an integer from 1 to 12")
    return month_index


def load_clause72_digitized_verification_tables() -> dict[str, Any]:
    return json.loads(_data_path().read_text(encoding="utf-8"))


load_clause72_digitized_verification_tables.__doc__ = _doc(
    "Load digitized Clause 7.2 Tables 23-26 and 28-34 as structured numerical data.",
    "Tables 23-26 and 28-34",
    "ISO52016_DATA_7_2_TABLES_23_26_28_34_DIGITIZED",
    "data = JSON(Tables 23-26 input data, Tables 28-34 reference output data).",
    "mixed explicit table units",
    "tests/test_hourly_verification_reference_digitization.py::test_digitized_metadata_loads_expected_tables",
    "Full hourly climate spreadsheet referenced by Clause 7.2 is not included; only Table 26 monthly values are digitized.",
    "load_clause72_digitized_verification_tables()['clause']",
    "'7.2'",
)


def get_clause72_digitized_input_table(table_number: str) -> dict[str, Any]:
    table_id = str(table_number)
    tables = load_clause72_digitized_verification_tables()["input_tables"]
    if table_id not in tables:
        raise ValueError("table_number must be one of 23, 24, 25, or 26 for input tables")
    return dict(tables[table_id])


get_clause72_digitized_input_table.__doc__ = _doc(
    "Return a digitized Clause 7.2 verification input table.",
    "Tables 23-26",
    "ISO52016_PROC_7_2_GET_DIGITIZED_INPUT_TABLE",
    "table = input_tables[table_number].",
    "mixed explicit input-table units",
    "tests/test_hourly_verification_reference_digitization.py::test_input_table_25_boundary_coefficients",
    "Returns table data; it does not create a full solver-ready input file by itself.",
    "get_clause72_digitized_input_table('25')['coefficients']['convective_internal_surface_hc_i']['upwards']",
    "5.0",
)


def get_clause72_digitized_reference_table(table_number: str) -> dict[str, Any]:
    table_id = str(table_number)
    tables = load_clause72_digitized_verification_tables()["reference_output_tables"]
    if table_id not in tables:
        raise ValueError("table_number must be one of 28, 29, 30, 31, 32, 33, or 34 for reference tables")
    return dict(tables[table_id])


get_clause72_digitized_reference_table.__doc__ = _doc(
    "Return a digitized Clause 7.2 verification reference-output table.",
    "Tables 28-34",
    "ISO52016_PROC_7_2_GET_DIGITIZED_REFERENCE_TABLE",
    "table = reference_output_tables[table_number].",
    "kWh, W, °C depending on table",
    "tests/test_hourly_verification_reference_digitization.py::test_reference_table_28_annual_heating_value",
    "Returns reference data only; no pass/fail tolerance is inferred.",
    "get_clause72_digitized_reference_table('28')['annual']['600']",
    "5133",
)


def list_clause72_digitized_reference_metrics() -> list[str]:
    return [
        "annual_heating_need_kwh",
        "annual_cooling_need_kwh",
        "monthly_heating_need_kwh",
        "monthly_cooling_need_kwh",
        "annual_average_operative_temperature_c",
        "monthly_average_operative_temperature_c",
        "heating_peak_kwh",
        "cooling_peak_kwh",
        "free_float_max_operative_temperature_c",
        "free_float_min_operative_temperature_c",
        "free_float_average_operative_temperature_c",
        "january_4_hourly_signed_load_w",
        "january_4_hourly_operative_temperature_c",
    ]


list_clause72_digitized_reference_metrics.__doc__ = _doc(
    "List metric identifiers available from the digitized Clause 7.2 reference-output tables.",
    "Tables 28-34",
    "ISO52016_PROC_7_2_LIST_DIGITIZED_REFERENCE_METRICS",
    "metrics = fixed list of implemented reference-output keys.",
    "dimensionless metric identifiers",
    "tests/test_hourly_verification_reference_digitization.py::test_metric_list_contains_peak_and_hourly_metrics",
    "The list reflects the digitized standard tables, not all possible solver outputs.",
    "'annual_heating_need_kwh' in list_clause72_digitized_reference_metrics()",
    "True",
)


def get_clause72_monthly_climate_value_26(*, metric_id: str, orientation: str | None = None, month_index: int) -> float:
    month = _month_index(month_index)
    table = get_clause72_digitized_input_table("26")
    if metric_id == "external_air_temperature_c":
        return float(table[metric_id][month - 1])
    if orientation is None:
        raise ValueError("orientation is required for solar irradiation metrics")
    orientation_id = str(orientation)
    if orientation_id not in table["orientations"]:
        raise ValueError("orientation must be one of N, E, S, W, or H")
    if metric_id not in {
        "total_solar_irradiation_kwh_m2",
        "total_diffuse_solar_irradiation_kwh_m2",
        "total_direct_solar_irradiation_kwh_m2",
    }:
        raise ValueError("unsupported Table 26 metric_id")
    return float(table[metric_id][orientation_id][month - 1])


get_clause72_monthly_climate_value_26.__doc__ = _doc(
    "Return one monthly Table 26 climate or solar value by metric, orientation, and month.",
    "Table 26",
    "ISO52016_PROC_7_2_GET_TABLE_26_VALUE",
    "value = Table26[metric][orientation][month] or Table26[temperature][month].",
    "°C or kWh/m²",
    "tests/test_hourly_verification_reference_digitization.py::test_table_26_south_total_solar_march",
    "Table 26 monthly data do not replace the required full hourly climate/solar spreadsheet.",
    "get_clause72_monthly_climate_value_26(metric_id='external_air_temperature_c', month_index=1)",
    "-1.7",
)


def build_clause72_case_reference_dataset(case_identifier: str) -> dict[str, Any]:
    case_id = _case_id(case_identifier)
    data = load_clause72_digitized_verification_tables()["reference_output_tables"]
    result: dict[str, Any] = {
        "audit_id": "ISO52016_PROC_7_2_CASE_REFERENCE_DATASET",
        "case_identifier": case_id,
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "clause": "7.2.4",
        "metrics": {},
        "source_tables": [],
    }
    if case_id in _CONTROLLED_CASE_IDS:
        result["metrics"]["monthly_heating_need_kwh"] = data["28"]["monthly"][case_id]
        result["metrics"]["annual_heating_need_kwh"] = data["28"]["annual"][case_id]
        result["metrics"]["monthly_cooling_need_kwh"] = data["29"]["monthly"][case_id]
        result["metrics"]["annual_cooling_need_kwh"] = data["29"]["annual"][case_id]
        result["metrics"]["monthly_average_operative_temperature_c"] = data["30"]["monthly"][case_id]
        result["metrics"]["annual_average_operative_temperature_c"] = data["30"]["annual"][case_id]
        result["metrics"]["heating_peak_kwh"] = data["31"]["heating_peak_kwh"][case_id]
        result["metrics"]["cooling_peak_kwh"] = data["31"]["cooling_peak_kwh"][case_id]
        result["metrics"]["january_4_hourly_signed_load_w"] = data["33"]["hourly_signed_load_w"][case_id]
        result["source_tables"] = ["28", "29", "30", "31", "33"]
    else:
        result["metrics"]["monthly_average_operative_temperature_c"] = data["30"]["monthly"][case_id]
        result["metrics"]["annual_average_operative_temperature_c"] = data["30"]["annual"][case_id]
        result["metrics"]["free_float_max_operative_temperature_c"] = data["32"]["max_c"][case_id]
        result["metrics"]["free_float_min_operative_temperature_c"] = data["32"]["min_c"][case_id]
        result["metrics"]["free_float_average_operative_temperature_c"] = data["32"]["average_c"][case_id]
        result["metrics"]["january_4_hourly_operative_temperature_c"] = data["34"]["hourly_operative_temperature_c"][case_id]
        result["source_tables"] = ["30", "32", "34"]
    result["full_reference_status"] = "digitized_reference_values_available_for_tables_28_to_34; july_27_outputs_require_external_or_spreadsheet_reference_if_needed"
    return result


build_clause72_case_reference_dataset.__doc__ = _doc(
    "Build the digitized reference-output dataset for one Clause 7.2 verification case.",
    "Tables 28-34",
    "ISO52016_PROC_7_2_CASE_REFERENCE_DATASET",
    "case_dataset = selected Tables 28-34 metrics relevant to the case control mode.",
    "kWh, W, °C",
    "tests/test_hourly_verification_reference_digitization.py::test_case_600_dataset_contains_monthly_and_peak_outputs",
    "July 27 hourly reference outputs are required by Clause 7.2 but are not present in the digitized Tables 28-34 text captured here; they remain an external/spreadsheet route if needed.",
    "build_clause72_case_reference_dataset('600')['metrics']['annual_heating_need_kwh']",
    "5133",
)


def get_clause72_reference_metric_value(case_identifier: str, metric_id: str, *, month_index: int | None = None, hour_index: int | None = None) -> float:
    dataset = build_clause72_case_reference_dataset(case_identifier)
    metric = dataset["metrics"].get(metric_id)
    if metric is None:
        raise ValueError(f"metric_id {metric_id!r} is not available for case {case_identifier}")
    if isinstance(metric, Sequence) and not isinstance(metric, (str, bytes)):
        if month_index is not None:
            idx = _month_index(month_index) - 1
        elif hour_index is not None:
            if not isinstance(hour_index, int) or isinstance(hour_index, bool) or not 1 <= hour_index <= 24:
                raise ValueError("hour_index must be an integer from 1 to 24")
            idx = hour_index - 1
        else:
            raise ValueError("month_index or hour_index is required for series metrics")
        return float(metric[idx])
    if month_index is not None or hour_index is not None:
        raise ValueError("month_index/hour_index must not be supplied for scalar metrics")
    return float(metric)


get_clause72_reference_metric_value.__doc__ = _doc(
    "Return one scalar, monthly, or hourly reference metric value for a Clause 7.2 case.",
    "Tables 28-34",
    "ISO52016_PROC_7_2_GET_REFERENCE_METRIC_VALUE",
    "value = case_dataset[metric] or case_dataset[metric][month/hour].",
    "kWh, W, or °C depending on metric",
    "tests/test_hourly_verification_reference_digitization.py::test_reference_metric_value_getters",
    "The caller must know whether a metric is scalar, monthly, or hourly; the function rejects ambiguous access.",
    "get_clause72_reference_metric_value('600', 'monthly_heating_need_kwh', month_index=1)",
    "1005.0",
)


def validate_clause72_digitized_tables() -> dict[str, Any]:
    data = load_clause72_digitized_verification_tables()
    errors: list[str] = []
    # Construction tables.
    for table_id in ["23", "24"]:
        table = data["input_tables"][table_id]
        for component_id, component in table["components"].items():
            if not component["layers_inside_to_outside"]:
                errors.append(f"Table {table_id} component {component_id} has no layers")
            if float(component["total_surface_to_surface_resistance_m2k_w"]) <= 0:
                errors.append(f"Table {table_id} component {component_id} total resistance must be positive")
    # Table 26 monthly arrays.
    table26 = data["input_tables"]["26"]
    if len(table26["external_air_temperature_c"]) != 12:
        errors.append("Table 26 external-air temperature series must have 12 values")
    for metric in ["total_solar_irradiation_kwh_m2", "total_diffuse_solar_irradiation_kwh_m2", "total_direct_solar_irradiation_kwh_m2"]:
        for orientation in table26["orientations"]:
            if len(table26[metric][orientation]) != 12:
                errors.append(f"Table 26 {metric}/{orientation} must have 12 values")
    # Reference tables.
    for table_id in ["28", "29"]:
        table = data["reference_output_tables"][table_id]
        for case_id in table["case_ids"]:
            if len(table["monthly"][case_id]) != 12:
                errors.append(f"Table {table_id} case {case_id} monthly series must have 12 values")
    table30 = data["reference_output_tables"]["30"]
    for case_id in table30["case_ids"]:
        if len(table30["monthly"][case_id]) != 12:
            errors.append(f"Table 30 case {case_id} monthly series must have 12 values")
    table33 = data["reference_output_tables"]["33"]
    for case_id in table33["case_ids"]:
        if len(table33["hourly_signed_load_w"][case_id]) != 24:
            errors.append(f"Table 33 case {case_id} hourly series must have 24 values")
    table34 = data["reference_output_tables"]["34"]
    for case_id in table34["case_ids"]:
        if len(table34["hourly_operative_temperature_c"][case_id]) != 24:
            errors.append(f"Table 34 case {case_id} hourly series must have 24 values")
    return {
        "audit_id": "ISO52016_PROC_7_2_VALIDATE_DIGITIZED_TABLES",
        "tables_checked": data["digitized_tables"],
        "errors": errors,
        "valid": not errors,
        "status": "valid" if not errors else "invalid",
    }


validate_clause72_digitized_tables.__doc__ = _doc(
    "Validate internal structural consistency of digitized Clause 7.2 input and reference tables.",
    "Tables 23-26 and 28-34",
    "ISO52016_PROC_7_2_VALIDATE_DIGITIZED_TABLES",
    "valid = all required components and monthly/hourly series lengths are present.",
    "dimensionless validation status",
    "tests/test_hourly_verification_reference_digitization.py::test_digitized_table_validation_passes",
    "This structural check does not prove that a solver matches the reference values.",
    "validate_clause72_digitized_tables()['valid']",
    "True",
)


def compare_calculated_metric_to_digitized_reference_7_2(*, case_identifier: str, metric_id: str, calculated_value: float, absolute_tolerance: float, month_index: int | None = None, hour_index: int | None = None) -> dict[str, Any]:
    if float(absolute_tolerance) < 0:
        raise ValueError("absolute_tolerance must be non-negative")
    reference = get_clause72_reference_metric_value(case_identifier, metric_id, month_index=month_index, hour_index=hour_index)
    calculated = float(calculated_value)
    error = calculated - reference
    return {
        "audit_id": "ISO52016_PROC_7_2_DIGITIZED_REFERENCE_COMPARISON",
        "case_identifier": _case_id(case_identifier),
        "metric_id": metric_id,
        "month_index": month_index,
        "hour_index": hour_index,
        "calculated_value": calculated,
        "reference_value": reference,
        "absolute_error": error,
        "absolute_error_magnitude": abs(error),
        "absolute_tolerance": float(absolute_tolerance),
        "pass_fail": "pass" if abs(error) <= float(absolute_tolerance) else "fail",
    }


compare_calculated_metric_to_digitized_reference_7_2.__doc__ = _doc(
    "Compare one calculated value to a digitized Clause 7.2 reference value using an explicit absolute tolerance.",
    "Tables 28-34",
    "ISO52016_PROC_7_2_DIGITIZED_REFERENCE_COMPARISON",
    "absolute_error = calculated - reference; pass if |absolute_error| <= absolute_tolerance.",
    "same unit as selected metric",
    "tests/test_hourly_verification_reference_digitization.py::test_digitized_reference_comparison_passes_with_explicit_tolerance",
    "Only one scalar comparison is performed; it is not an end-to-end verification run.",
    "compare_calculated_metric_to_digitized_reference_7_2(case_identifier='600', metric_id='annual_heating_need_kwh', calculated_value=5133, absolute_tolerance=0)['pass_fail']",
    "'pass'",
)


def summarize_hourly_method_verification_reference_tables_23_26_and_28_34_digitization(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    data = dict(input_data or {})
    case_ids = data.get("case_identifiers", sorted(_VALID_CASE_IDS))
    if not isinstance(case_ids, Sequence) or isinstance(case_ids, (str, bytes)):
        raise ValueError("case_identifiers must be a list when provided")
    normalized_case_ids = [_case_id(str(case_id)) for case_id in case_ids]
    validation = validate_clause72_digitized_tables()
    datasets = [build_clause72_case_reference_dataset(case_id) for case_id in normalized_case_ids]
    comparison = None
    if isinstance(data.get("comparison"), Mapping):
        comp = data["comparison"]
        comparison = compare_calculated_metric_to_digitized_reference_7_2(
            case_identifier=str(comp["case_identifier"]),
            metric_id=str(comp["metric_id"]),
            calculated_value=float(comp["calculated_value"]),
            absolute_tolerance=float(comp["absolute_tolerance"]),
            month_index=comp.get("month_index"),
            hour_index=comp.get("hour_index"),
        )
    return {
        "audit_id": "ISO52016_PROC_7_2_TABLES_23_26_28_34_DIGITIZATION_SUMMARY",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "clause": "7.2",
        "digitized_input_tables": ["23", "24", "25", "26"],
        "digitized_reference_output_tables": ["28", "29", "30", "31", "32", "33", "34"],
        "validation": validation,
        "case_reference_datasets": datasets,
        "comparison": comparison,
        "remaining_release_gates": [
            "full hourly climate and solar spreadsheet import for Table 26 hourly data",
            "end-to-end execution of cases 600, 640, 900, 940, 600FF, and 900FF",
            "explicit project tolerance policy for all reported metrics",
            "Clause 7.2 validation report generated from real solver outputs",
        ],
        "verification_passed": False,
        "status": "digitized_reference_tables_ready_for_solver_comparison_not_end_to_end_verified",
    }


summarize_hourly_method_verification_reference_tables_23_26_and_28_34_digitization.__doc__ = _doc(
    "Summarize the digitized Clause 7.2 verification input and reference tables and optional comparison row.",
    "Tables 23-26 and 28-34",
    "ISO52016_PROC_7_2_TABLES_23_26_28_34_DIGITIZATION_SUMMARY",
    "summary = structural validation + per-case reference datasets + optional scalar comparison + release gates.",
    "mixed verification metadata and reference values",
    "tests/test_hourly_verification_reference_digitization.py::test_summary_builds_all_case_datasets",
    "The summary does not claim full verification because solver execution and tolerance policy remain separate gates.",
    "summarize_hourly_method_verification_reference_tables_23_26_and_28_34_digitization({'case_identifiers': ['600']})['case_reference_datasets'][0]['case_identifier']",
    "'600'",
)


def write_hourly_verification_reference_digitization_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    payload = dict(_as_mapping(summary, "summary"))
    output_path = Path(output_dir)
    output_path.mkdir(parents=True, exist_ok=True)
    json_path = output_path / f"{file_stem}.json"
    md_path = output_path / f"{file_stem}.md"
    json_path.write_text(json.dumps(payload, indent=2, ensure_ascii=False), encoding="utf-8")
    md_path.write_text(
        "# Clause 7.2 verification reference-table digitization\n\n"
        f"Clause: `{payload.get('clause')}`\n\n"
        f"Input tables digitized: `{', '.join(payload.get('digitized_input_tables', []))}`\n\n"
        f"Reference tables digitized: `{', '.join(payload.get('digitized_reference_output_tables', []))}`\n\n"
        f"Validation status: `{payload.get('validation', {}).get('status')}`\n\n"
        f"Status: `{payload.get('status')}`\n\n"
        f"Verification passed: `{payload.get('verification_passed')}`\n\n"
        "Remaining release gates:\n"
        + "\n".join(f"- {item}" for item in payload.get("remaining_release_gates", []))
        + "\n",
        encoding="utf-8",
    )
    return {"json_report_path": str(json_path), "markdown_report_path": str(md_path)}


write_hourly_verification_reference_digitization_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for the Clause 7.2 reference-table digitization summary.",
    "Tables 23-26 and 28-34",
    "ISO52016_PROC_7_2_WRITE_REFERENCE_DIGITIZATION_REPORT",
    "Serialize summary to JSON and write a concise Markdown status report.",
    "filesystem paths",
    "tests/test_hourly_verification_reference_digitization.py::test_write_reference_digitization_report_files",
    "Markdown output is a digitization status report, not a final verification report.",
    "write_hourly_verification_reference_digitization_report_files({'clause': '7.2'}, '.', 'tmp')['json_report_path'].endswith('.json')",
    "True",
)
