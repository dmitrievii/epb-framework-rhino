"""BESTEST940 v2.93 single-workbook cached input/output validation source.

This module records the user-requested switch from generic Excel source policy to using
``Demo_ISO_52016-1_v2.93_BEST940_2025-08-12.xlsm`` as the primary validation source,
because that workbook contains both the input interface and cached output tables.
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.73_best940_v293_single_workbook_cached_input_output_validation_source"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "best940_v293_single_workbook_cached_validation_v073.json"


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def _as_list(value: Any, name: str) -> list[Any]:
    if not isinstance(value, list):
        raise ValueError(f"{name} must be a list")
    return value


def load_best940_v293_single_workbook_metadata_v0_73() -> dict[str, Any]:
    """
    Summary:
        Load the v0.73 cached validation metadata extracted from the single BESTEST940 workbook.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.2 with supporting workbook input/output tables for Clauses 6.3, 6.5 and 6.6
        Annex: None
        Equation/Table: Tables 28, 29, 30, 31 and 33 screening comparison for case 940
        Audit ID: ISO52016_PROC_7_2_BEST940_V293_SINGLE_WORKBOOK_METADATA_V073
        Normative status: validation support procedure / cached workbook evidence register

    Mathematical form:
        metadata = JSON(data/best940_v293_single_workbook_cached_validation_v073.json).

    Parameters:
        None.

    Returns:
        Type: dict[str, object]
        Unit: mixed validation metadata
        Meaning: Workbook source hash, sheet role map, cached output values, and screening comparison metrics.

    Assumptions:
        - The workbook is treated as one calculation source because it contains both inputs and cached outputs.
        - Cached values are read from the workbook as stored values; the package does not execute VBA macros.
        - Code.txt is not used for validation.

    Limitations:
        - Cached workbook output is not the same as an independently rerun macro calculation.
        - No package-solver-to-Excel comparison is performed in v0.73.
        - Final Clause 7.2 validation is not claimed.
        - No legal compliance or certification is claimed.

    Raises:
        OSError: If the metadata JSON file is missing or unreadable.
        json.JSONDecodeError: If the metadata JSON is malformed.

    Examples:
        >>> load_best940_v293_single_workbook_metadata_v0_73()["workbook_source"]["case_id"]
        'BESTEST940'

    Tests:
        Unit tests: tests/test_best940_v293_single_workbook_cached_validation.py.
    """
    return json.loads(_data_path().read_text(encoding="utf-8"))


def build_best940_v293_single_workbook_source_register_7_2(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """Build the source register for the v2.93 BESTEST940 calculation workbook."""
    metadata = load_best940_v293_single_workbook_metadata_v0_73() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    source = dict(_as_mapping(metadata.get("workbook_source", {}), "workbook_source"))
    sheet_roles = dict(_as_mapping(metadata.get("sheet_roles", {}), "sheet_roles"))
    return {
        "audit_id": "ISO52016_PROC_7_2_BEST940_V293_SINGLE_WORKBOOK_SOURCE_REGISTER",
        "status": "single_xlsm_source_registered_for_input_and_output_validation",
        "file_name": source.get("file_name"),
        "sha256": source.get("sha256"),
        "case_id": source.get("case_id"),
        "workbook_version": source.get("workbook_version"),
        "macro_execution_status": source.get("macro_execution_status"),
        "input_sheets": sheet_roles.get("inputs", []),
        "output_sheets": sheet_roles.get("outputs", []),
        "calculation_sheets": sheet_roles.get("calculations", []),
        "code_txt_used_for_validation": False,
    }


def extract_best940_v293_cached_reference_outputs_7_2(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """Return cached Output_m, Output_t and Output_details values extracted from the BESTEST940 workbook."""
    metadata = load_best940_v293_single_workbook_metadata_v0_73() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    cached = dict(_as_mapping(metadata.get("cached_excel_outputs", {}), "cached_excel_outputs"))
    annual = dict(_as_mapping(cached.get("annual", {}), "annual"))
    monthly = dict(_as_mapping(cached.get("monthly", {}), "monthly"))
    jan4 = _as_list(cached.get("january_4_hourly_signed_load_w", []), "january_4_hourly_signed_load_w")
    return {
        "audit_id": "ISO52016_PROC_7_2_BEST940_V293_CACHED_OUTPUT_EXTRACT",
        "status": "cached_excel_outputs_available",
        "annual_heating_kwh": annual.get("heating_kwh"),
        "annual_cooling_kwh": annual.get("cooling_kwh"),
        "annual_average_operative_temperature_c": annual.get("average_operative_temperature_c"),
        "peak_heating_kw_equivalent": cached.get("peak_heating_kwh_equivalent"),
        "peak_cooling_kw_equivalent_magnitude": cached.get("peak_cooling_kwh_equivalent_magnitude"),
        "monthly_heating_kwh": monthly.get("heating_kwh", []),
        "monthly_cooling_kwh": monthly.get("cooling_kwh", []),
        "monthly_average_operative_temperature_c": monthly.get("average_operative_temperature_c", []),
        "january_4_hourly_signed_load_w": jan4,
        "january_4_heating_kwh": cached.get("january_4_heating_kwh"),
        "january_4_cooling_kwh": cached.get("january_4_cooling_kwh"),
        "january_4_hour_count": len(jan4),
    }


def compare_best940_v293_cached_outputs_to_clause72_reference_7_2(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """Compare cached BESTEST940 workbook outputs to digitized ISO 52016-1 Clause 7.2 reference values."""
    metadata = load_best940_v293_single_workbook_metadata_v0_73() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    comparison = dict(_as_mapping(metadata.get("comparison_to_digitized_iso_reference", {}), "comparison_to_digitized_iso_reference"))
    return {
        "audit_id": "ISO52016_PROC_7_2_BEST940_V293_CACHED_OUTPUT_REFERENCE_SCREENING",
        "status": comparison.get("status", "screening_cached_workbook_vs_digitized_clause72_reference_not_python_solver_validation"),
        "annual_heating": comparison.get("annual_heating"),
        "annual_cooling": comparison.get("annual_cooling"),
        "annual_average_operative_temperature": comparison.get("annual_average_operative_temperature"),
        "peak_heating": comparison.get("peak_heating"),
        "peak_cooling": comparison.get("peak_cooling"),
        "january_4_heating": comparison.get("january_4_heating"),
        "january_4_cooling": comparison.get("january_4_cooling"),
        "monthly_heating": comparison.get("monthly_heating", []),
        "monthly_cooling": comparison.get("monthly_cooling", []),
        "january_4_hourly_load": comparison.get("january_4_hourly_load", []),
        "final_clause_7_2_validation_claimed": False,
    }


def build_best940_v293_neutral_schema_route_7_2(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """Build the neutral schema route using the same workbook for input sections and output targets."""
    metadata = load_best940_v293_single_workbook_metadata_v0_73() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    route = dict(_as_mapping(metadata.get("neutral_schema_route", {}), "neutral_schema_route"))
    dimensions = dict(_as_mapping(metadata.get("sheet_dimensions", {}), "sheet_dimensions"))
    return {
        "audit_id": "ISO52016_PROC_7_2_BEST940_V293_NEUTRAL_SCHEMA_ROUTE",
        "status": "same_workbook_input_output_route_ready_for_next_solver_mapping",
        "case_id": route.get("case_id"),
        "source_register": route.get("source_register"),
        "input_sections": route.get("input_sections", []),
        "reference_output_sections": route.get("reference_output_sections", []),
        "sheet_dimensions": dimensions,
        "comparison_basis": route.get("comparison_basis"),
        "python_package_comparison_status": route.get("python_package_comparison_status"),
    }


def summarize_best940_v293_single_workbook_validation_v0_73(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """Summarize v0.73 validation-source status for the BESTEST940 v2.93 calculation workbook."""
    metadata = load_best940_v293_single_workbook_metadata_v0_73() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return {
        "package_version": PACKAGE_VERSION,
        "audit_id": "ISO52016_PROC_7_2_BEST940_V293_SINGLE_WORKBOOK_SUMMARY_V073",
        "status": "best940_v293_single_workbook_cached_input_output_source_registered",
        "source_register": build_best940_v293_single_workbook_source_register_7_2(metadata),
        "cached_outputs": extract_best940_v293_cached_reference_outputs_7_2(metadata),
        "reference_screening": compare_best940_v293_cached_outputs_to_clause72_reference_7_2(metadata),
        "neutral_schema_route": build_best940_v293_neutral_schema_route_7_2(metadata),
        "claims": metadata.get("claims", {}),
        "next_step": metadata.get("next_step"),
    }


def write_best940_v293_single_workbook_validation_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    """Write JSON and Markdown reports for the v0.73 BESTEST940 single-workbook validation source."""
    summary_map = dict(_as_mapping(summary, "summary"))
    if not file_stem:
        raise ValueError("file_stem must be non-empty")
    out = Path(output_dir)
    out.mkdir(parents=True, exist_ok=True)
    json_path = out / f"{file_stem}.json"
    md_path = out / f"{file_stem}.md"
    json_path.write_text(json.dumps(summary_map, indent=2, ensure_ascii=False), encoding="utf-8")

    source = dict(_as_mapping(summary_map.get("source_register", {}), "source_register"))
    cached = dict(_as_mapping(summary_map.get("cached_outputs", {}), "cached_outputs"))
    screening = dict(_as_mapping(summary_map.get("reference_screening", {}), "reference_screening"))
    ah = dict(_as_mapping(screening.get("annual_heating", {}), "annual_heating"))
    ac = dict(_as_mapping(screening.get("annual_cooling", {}), "annual_cooling"))
    peak_h = dict(_as_mapping(screening.get("peak_heating", {}), "peak_heating"))
    peak_c = dict(_as_mapping(screening.get("peak_cooling", {}), "peak_cooling"))

    md = [
        "# v0.73 BESTEST940 v2.93 single-workbook cached validation source",
        "",
        f"Package version: `{summary_map.get('package_version')}`",
        "",
        "## Source policy",
        "",
        f"- Workbook: `{source.get('file_name')}`",
        f"- Case: `{source.get('case_id')}`",
        f"- Workbook version: `{source.get('workbook_version')}`",
        f"- Macro execution status: `{source.get('macro_execution_status')}`",
        "- Validation source: same `.xlsm` workbook for inputs and cached outputs.",
        "- `Code.txt` is not used for validation.",
        "",
        "## Cached Excel outputs",
        "",
        f"- Annual heating: `{cached.get('annual_heating_kwh'):.6f}` kWh",
        f"- Annual cooling: `{cached.get('annual_cooling_kwh'):.6f}` kWh",
        f"- Annual average operative temperature: `{cached.get('annual_average_operative_temperature_c'):.6f}` °C",
        f"- Peak heating equivalent: `{cached.get('peak_heating_kw_equivalent'):.6f}` kW",
        f"- Peak cooling equivalent magnitude: `{cached.get('peak_cooling_kw_equivalent_magnitude'):.6f}` kW",
        f"- January 4 hourly load rows: `{cached.get('january_4_hour_count')}`",
        "",
        "## Screening against digitized Clause 7.2 case 940 references",
        "",
        "This is a cached-workbook screening comparison, not a package solver validation.",
        "",
        "| Metric | Excel cached | Clause 7.2 reference | Difference | Relative difference |",
        "|---|---:|---:|---:|---:|",
        f"| Annual heating | {ah.get('excel'):.3f} kWh | {ah.get('reference'):.3f} kWh | {ah.get('difference'):.3f} kWh | {ah.get('relative_difference_percent'):.3f} % |",
        f"| Annual cooling | {ac.get('excel'):.3f} kWh | {ac.get('reference'):.3f} kWh | {ac.get('difference'):.3f} kWh | {ac.get('relative_difference_percent'):.3f} % |",
        f"| Peak heating | {peak_h.get('excel_kwh_equivalent'):.3f} kW | {peak_h.get('reference_kwh'):.3f} kW | {peak_h.get('difference'):.3f} kW | n/a |",
        f"| Peak cooling | {peak_c.get('excel_kwh_equivalent_magnitude'):.3f} kW | {peak_c.get('reference_kwh'):.3f} kW | {peak_c.get('difference'):.3f} kW | n/a |",
        "",
        "## Claims",
        "",
        f"- Excel VBA macro executed in package environment: `{summary_map.get('claims', {}).get('excel_vba_macro_executed')}`",
        f"- Python solver compared to Excel: `{summary_map.get('claims', {}).get('python_solver_compared_to_excel')}`",
        f"- Final Clause 7.2 validation claimed: `{summary_map.get('claims', {}).get('final_clause_7_2_validation_claimed')}`",
        "",
        f"Next step: `{summary_map.get('next_step')}`",
        "",
    ]
    md_path.write_text("\n".join(md), encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}

_GENERIC_PUBLIC_DOC = """
Summary:
    Public validation-support function for the v0.73 BESTEST940 v2.93 single-workbook cached input/output validation source.

Standard reference:
    Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
    Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
    Clause: 7.2 with supporting workbook input/output tables for Clauses 6.3, 6.5 and 6.6
    Annex: None
    Equation/Table: Tables 28, 29, 30, 31 and 33 screening comparison for BESTEST940
    Audit ID: ISO52016_PROC_7_2_BEST940_V293_SINGLE_WORKBOOK_VALIDATION_SOURCE_V073
    Normative status: validation support procedure / cached workbook evidence register

Parameters:
    input_data:
        Type: dict[str, object] | None
        Unit: mixed validation metadata
        Meaning: Optional override for the pre-extracted workbook validation metadata.
        Valid range: None or mapping compatible with data/best940_v293_single_workbook_cached_validation_v073.json.
        Source: caller or package data file.
    summary:
        Type: dict[str, object]
        Unit: mixed validation metadata
        Meaning: Summary returned by summarize_best940_v293_single_workbook_validation_v0_73.
        Valid range: Mapping returned by this module.
        Source: this module.
    output_dir:
        Type: str | pathlib.Path
        Unit: path
        Meaning: Destination directory for report files.
        Valid range: Writable directory path.
        Source: caller.
    file_stem:
        Type: str
        Unit: filename stem
        Meaning: Report filename stem without extension.
        Valid range: Non-empty filename-compatible string.
        Source: caller.

Returns:
    Type: dict[str, object]
    Unit: dimensionless metadata, kWh, kW, W, °C, percent, and path strings depending on function.
    Meaning: Source register, cached outputs, reference screening, neutral schema route, summary, or report paths.

Assumptions:
    - The user selected Demo_ISO_52016-1_v2.93_BEST940_2025-08-12.xlsm as the validation source because it contains both input and output sheets.
    - Cached workbook values are used as stored; Excel VBA is not executed in the package environment.
    - Code.txt is not used for validation from v0.72 onward.

Sign convention:
    - Heating energy and heating load magnitudes are positive.
    - Cooling energy is reported as a positive annual/monthly need in Output_m.
    - Hourly signed load values retain the workbook sign convention where negative values represent cooling.
    - Delta values are Excel cached value minus digitized Clause 7.2 reference value.

Unit convention:
    - Energy needs are kWh.
    - Peak hourly loads are treated as kW-equivalent because the workbook stores W and Clause 7.2 peak loads are hourly-integrated kWh values.
    - Temperatures are °C.
    - Hourly loads are W.

Applicability:
    - Applies to the uploaded v2.93 BESTEST940 calculation workbook.
    - Applies as validation-source registration and cached-output target extraction before package-solver comparison.
    - Supports later neutral input extraction from Method_input, Input_GrFl, Input_0, Input_p, Input_t and ClimDat_t.

Limitations:
    - Does not execute or verify Excel VBA macros.
    - Does not recalculate workbook formulas.
    - Does not compare the Python package solver to the cached workbook target in v0.73.
    - Final Clause 7.2 verification and legal certification are not claimed.

Raises:
    ValueError: If metadata or report inputs have an invalid structure.
    OSError: If report files cannot be written or the metadata file cannot be read.
    json.JSONDecodeError: If the metadata JSON is malformed.

Examples:
    >>> summarize_best940_v293_single_workbook_validation_v0_73()["source_register"]["case_id"]
    'BESTEST940'

Tests:
    Unit tests:
        - tests/test_best940_v293_single_workbook_cached_validation.py
    Validation cases:
        - v0_73_best940_v293_single_workbook_cached_validation

Implementation notes:
    - The workbook itself is not redistributed; the package stores hashes and extracted metadata/results.
    - This module supersedes the generic Excel-source route for the next validation step by selecting the BESTEST940 v2.93 workbook.
"""

for _fn in [
    load_best940_v293_single_workbook_metadata_v0_73,
    build_best940_v293_single_workbook_source_register_7_2,
    extract_best940_v293_cached_reference_outputs_7_2,
    compare_best940_v293_cached_outputs_to_clause72_reference_7_2,
    build_best940_v293_neutral_schema_route_7_2,
    summarize_best940_v293_single_workbook_validation_v0_73,
    write_best940_v293_single_workbook_validation_report_files,
]:
    _fn.__doc__ = _GENERIC_PUBLIC_DOC
