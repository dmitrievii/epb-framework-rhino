"""Case 600 official-input extraction and Excel macro Output_details cached-result support."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping

from .hourly_verification_reference_digitization import get_clause72_reference_metric_value

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.70_external_code_case600_official_input_extraction_or_excel_macro_case600_output_details"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "external_code_case600_official_input_or_excel_macro_output_details_v070.json"


def _doc(summary: str, audit_id: str, mathematical_form: str, returns: str, tests: str, limitations: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.2 and 7.3
        Annex: None
        Equation/Table: Clause 7.2 Tables 28-34 as reference target; Excel Output_details cached ASHRAE 140-style section as external evidence
        Audit ID: {audit_id}
        Normative status: validation-support extraction procedure, not a thermal equation

    Mathematical form:
        {mathematical_form}

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed validation metadata
            Meaning: Optional metadata override for cached Excel Output_details and official-input extraction fields.
            Valid range: None or mapping compatible with this module's summary functions.
            Source: caller or data/external_code_case600_official_input_or_excel_macro_output_details_v070.json.
        output_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Destination directory for JSON and Markdown validation-support reports.
            Valid range: Writable directory path.
            Source: caller.
        file_stem:
            Type: str
            Unit: filename stem
            Meaning: Output report filename stem without extension.
            Valid range: Non-empty filename-compatible string.
            Source: caller.

    Returns:
        Type: {returns}
        Unit: kWh, MWh, kW, W, percent, path strings, status strings, or metadata
        Meaning: Extracted workbook metadata, normalized metrics, comparison rows, summary report, or report file paths.

    Assumptions:
        - The v3.00 workbook supplied in the package intake contains cached Output_details values for BESTEST600 / DRYCOLD.
        - This module does not execute Excel VBA macros; it records cached values extracted from the supplied calculated workbook.
        - The extracted v3.00 workbook values are useful validation evidence but are not automatically the ISO 52016-1:2017 Clause 7.2 reference values.
        - Final pass/fail validation requires an exact input-basis match across package solver, external Code.txt, and Excel workbook.

    Sign convention:
        - Heating and cooling annual/monthly load values are reported as positive energy needs.
        - Later hourly signed-load comparisons shall retain heating positive and cooling negative.

    Unit convention:
        - Workbook annual-load section reports MWh; normalized metrics also provide kWh.
        - Workbook peak-load section reports kW.
        - Reference-table annual and monthly metrics are kWh.
        - Relative error is percent of the reference value where the reference value is non-zero.

    Applicability:
        - Applies to code-first validation development for Clause 7.2 case 600.
        - Applies to extraction of cached ASHRAE 140-style Output_details from the EPB Center v3.00 workbook package.
        - Applies before final Excel macro execution and before external Code.txt is rerun with exact official workbook input.

    Limitations:
        - {limitations}
        - No Excel/VBA macro is executed by this module.
        - No final Clause 7.2 verification or legal certification is claimed.

    Raises:
        ValueError: If required metadata or report filename fields are missing or invalid.
        OSError: If report files cannot be written.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - v0_70_case600_excel_output_details_cached_extraction

    Implementation notes:
        - The module deliberately separates extraction success from validation pass/fail.
        - Differences between v3.00 Excel cached values and ISO 52016-1:2017 tables are classified as version/input-basis issues until exact inputs are proven identical.
    """


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def _as_number(value: Any, name: str) -> float:
    if isinstance(value, bool) or not isinstance(value, (int, float)):
        raise ValueError(f"{name} must be numeric")
    return float(value)


def _relative_error_percent(calculated: float, reference: float) -> float | None:
    if reference == 0:
        return None
    return 100.0 * (calculated - reference) / reference


def load_case600_official_input_or_excel_macro_output_details_metadata_v0_70() -> dict[str, Any]:
    path = _data_path()
    if not path.exists():
        return {
            "package_version": PACKAGE_VERSION,
            "standard": STANDARD_NAME,
            "standard_version": STANDARD_VERSION,
            "case_identifier": "600",
            "status": "metadata_file_not_yet_written_runtime_fallback",
            "claims": {
                "case600_validation_claim_allowed": False,
                "full_clause_7_2_validation_claim_allowed": False,
                "legal_certification": False,
            },
        }
    return json.loads(path.read_text(encoding="utf-8"))


load_case600_official_input_or_excel_macro_output_details_metadata_v0_70.__doc__ = _doc(
    "Load v0.70 case-600 official-input / Excel Output_details extraction metadata.",
    "ISO52016_PROC_7_2_CASE600_EXCEL_OUTPUT_DETAILS_METADATA_V070",
    "metadata = JSON(data/external_code_case600_official_input_or_excel_macro_output_details_v070.json).",
    "dict[str, object] metadata",
    "tests/test_external_code_case600_official_input_or_excel_macro_output_details.py::test_metadata_loads_cached_excel_case600_output_details",
    "The metadata stores extracted cached workbook values and does not prove macro execution in the package runtime.",
    "load_case600_official_input_or_excel_macro_output_details_metadata_v0_70()['case_identifier']",
    "'600'",
)


def build_case600_official_input_extraction_manifest_7_2(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    metadata = dict(load_case600_official_input_or_excel_macro_output_details_metadata_v0_70() if input_data is None else _as_mapping(input_data, "input_data"))
    source = _as_mapping(metadata.get("source_register", {}), "source_register")
    method = _as_mapping(metadata.get("method_input_cached_values", {}), "method_input_cached_values")
    climate = _as_mapping(metadata.get("climate_cached_values", {}), "climate_cached_values")
    return {
        "audit_id": "ISO52016_PROC_7_2_CASE600_OFFICIAL_INPUT_EXTRACTION_MANIFEST",
        "status": "official_input_source_identified_excel_cached_values_available",
        "case_identifier": metadata.get("case_identifier", "600"),
        "source_archive": source.get("source_archive"),
        "source_archive_member": source.get("source_archive_member"),
        "source_archive_member_sha256": source.get("source_archive_member_sha256"),
        "input_file_name": method.get("input_file_name"),
        "input_case_identifier": method.get("input_case_identifier"),
        "climate_file_name": method.get("climate_file_name"),
        "climate_identifier": method.get("climate_identifier"),
        "climate_label": climate.get("climate_label"),
        "output_sheet": source.get("output_sheet"),
        "macro_execution_status": _as_mapping(metadata.get("macro_execution", {}), "macro_execution").get("status"),
        "ready_for_external_code_exact_input_mapping": True,
        "ready_for_final_clause72_pass_fail": False,
    }


build_case600_official_input_extraction_manifest_7_2.__doc__ = _doc(
    "Build the v0.70 source manifest for Case 600 official workbook input and cached Output_details extraction.",
    "ISO52016_PROC_7_2_CASE600_OFFICIAL_INPUT_EXTRACTION_MANIFEST",
    "manifest = selected source_register + Method_input + ClimDat_t metadata fields.",
    "dict[str, object] manifest",
    "tests/test_external_code_case600_official_input_or_excel_macro_output_details.py::test_official_input_manifest_identifies_best600_drycold_sources",
    "The manifest identifies sources and cached values but does not guarantee that an external solver uses identical inputs.",
    "build_case600_official_input_extraction_manifest_7_2()['climate_identifier']",
    "'DRYCOLD'",
)


def extract_case600_excel_output_details_cached_metrics_7_2(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    metadata = dict(load_case600_official_input_or_excel_macro_output_details_metadata_v0_70() if input_data is None else _as_mapping(input_data, "input_data"))
    output = _as_mapping(metadata.get("excel_output_details_case600", {}), "excel_output_details_case600")
    annual = _as_mapping(output.get("annual_loads", {}), "annual_loads")
    peaks = _as_mapping(output.get("annual_hourly_integrated_peak_loads", {}), "annual_hourly_integrated_peak_loads")
    monthly = output.get("monthly_conditioned_zone_loads", [])
    if not isinstance(monthly, list) or len(monthly) != 12:
        raise ValueError("monthly_conditioned_zone_loads must contain 12 rows")
    heating_kwh = _as_number(annual.get("heating_kwh"), "annual.heating_kwh")
    cooling_kwh = _as_number(annual.get("cooling_kwh"), "annual.cooling_kwh")
    return {
        "audit_id": "ISO52016_PROC_7_2_CASE600_EXCEL_OUTPUT_DETAILS_CACHED_METRICS",
        "status": "cached_excel_output_details_metrics_extracted",
        "case_identifier": metadata.get("case_identifier", "600"),
        "source_status": output.get("source_status"),
        "annual_heating_need_kwh": heating_kwh,
        "annual_cooling_need_kwh": cooling_kwh,
        "annual_heating_need_mwh": _as_number(annual.get("heating_mwh"), "annual.heating_mwh"),
        "annual_cooling_need_mwh": _as_number(annual.get("cooling_mwh"), "annual.cooling_mwh"),
        "peak_heating_kw": _as_number(peaks.get("heating_kw"), "peaks.heating_kw"),
        "peak_cooling_kw": _as_number(peaks.get("cooling_kw"), "peaks.cooling_kw"),
        "peak_heating_time": {"month": peaks.get("heating_month"), "day": peaks.get("heating_day"), "hour": peaks.get("heating_hour")},
        "peak_cooling_time": {"month": peaks.get("cooling_month"), "day": peaks.get("cooling_day"), "hour": peaks.get("cooling_hour")},
        "monthly_heating_need_kwh": [_as_number(row.get("heating_need_kwh"), "monthly.heating_need_kwh") for row in monthly],
        "monthly_cooling_need_kwh": [_as_number(row.get("cooling_need_kwh"), "monthly.cooling_need_kwh") for row in monthly],
        "monthly_rows": monthly,
        "final_clause_7_2_validation_claimed": False,
    }


extract_case600_excel_output_details_cached_metrics_7_2.__doc__ = _doc(
    "Extract normalized annual, monthly, and peak metrics from cached Case 600 Excel Output_details values.",
    "ISO52016_PROC_7_2_CASE600_EXCEL_OUTPUT_DETAILS_CACHED_METRICS",
    "annual_kWh = workbook_MWh * 1000; monthly_kWh = cached Output_details monthly rows.",
    "dict[str, object] normalized cached metrics",
    "tests/test_external_code_case600_official_input_or_excel_macro_output_details.py::test_extract_cached_excel_metrics_contains_annual_and_monthly_values",
    "The extraction is only as fresh as the cached workbook values; macros are not run in this function.",
    "round(extract_case600_excel_output_details_cached_metrics_7_2()['annual_heating_need_kwh'], 1)",
    "5384.7",
)


def compare_case600_excel_cached_output_to_clause72_reference_7_2(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    metrics = extract_case600_excel_output_details_cached_metrics_7_2(input_data)
    comparison_rows: list[dict[str, Any]] = []
    metric_pairs = [
        ("annual_heating_need_kwh", metrics["annual_heating_need_kwh"]),
        ("annual_cooling_need_kwh", metrics["annual_cooling_need_kwh"]),
    ]
    for metric_id, calculated in metric_pairs:
        reference = get_clause72_reference_metric_value("600", metric_id)
        diff = float(calculated) - reference
        comparison_rows.append({
            "metric_id": metric_id,
            "excel_cached_value": float(calculated),
            "reference_value": reference,
            "difference": diff,
            "relative_difference_percent": _relative_error_percent(float(calculated), reference),
            "pass_fail": "not_applicable_reference_version_or_input_basis_not_identical",
            "classification": "EXCEL_REFERENCE_VERSION_OR_INPUT_BASIS_DIFFERENCE",
        })
    monthly_rows: list[dict[str, Any]] = []
    for idx, value in enumerate(metrics["monthly_heating_need_kwh"], start=1):
        reference = get_clause72_reference_metric_value("600", "monthly_heating_need_kwh", month_index=idx)
        monthly_rows.append({
            "metric_id": "monthly_heating_need_kwh",
            "month_index": idx,
            "excel_cached_value": value,
            "reference_value": reference,
            "difference": value - reference,
            "relative_difference_percent": _relative_error_percent(value, reference),
        })
    for idx, value in enumerate(metrics["monthly_cooling_need_kwh"], start=1):
        reference = get_clause72_reference_metric_value("600", "monthly_cooling_need_kwh", month_index=idx)
        monthly_rows.append({
            "metric_id": "monthly_cooling_need_kwh",
            "month_index": idx,
            "excel_cached_value": value,
            "reference_value": reference,
            "difference": value - reference,
            "relative_difference_percent": _relative_error_percent(value, reference),
        })
    return {
        "audit_id": "ISO52016_PROC_7_2_CASE600_EXCEL_OUTPUT_DETAILS_REFERENCE_SCREENING",
        "status": "excel_cached_output_details_extracted_reference_screening_only",
        "case_identifier": "600",
        "comparison_rows": comparison_rows,
        "monthly_screening_rows": monthly_rows,
        "reason_no_pass_fail": "The v3.00 workbook uses corrected BESTEST gains and layer-based thermal capacity, while the ISO 52016-1:2017 Clause 7.2 tables represent the published 2017 reference; cached workbook values were extracted but macros were not executed here.",
        "final_clause_7_2_validation_claimed": False,
        "verification_passed": False,
    }


compare_case600_excel_cached_output_to_clause72_reference_7_2.__doc__ = _doc(
    "Screen cached Case 600 Excel Output_details values against digitized Clause 7.2 reference metrics.",
    "ISO52016_PROC_7_2_CASE600_EXCEL_OUTPUT_DETAILS_REFERENCE_SCREENING",
    "difference = excel_cached_value - ISO_2017_reference; relative_difference = 100*difference/reference.",
    "dict[str, object] screening comparison",
    "tests/test_external_code_case600_official_input_or_excel_macro_output_details.py::test_compare_cached_excel_output_is_screening_only_not_pass_fail",
    "The comparison deliberately suppresses pass/fail because reference version and input basis are not proven identical.",
    "compare_case600_excel_cached_output_to_clause72_reference_7_2()['final_clause_7_2_validation_claimed']",
    "False",
)


def summarize_external_code_case600_official_input_or_excel_macro_output_details_v0_70(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    metadata = load_case600_official_input_or_excel_macro_output_details_metadata_v0_70() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    manifest = build_case600_official_input_extraction_manifest_7_2(metadata)
    metrics = extract_case600_excel_output_details_cached_metrics_7_2(metadata)
    comparison = compare_case600_excel_cached_output_to_clause72_reference_7_2(metadata)
    return {
        "package_version": PACKAGE_VERSION,
        "standard": STANDARD_NAME,
        "standard_version": STANDARD_VERSION,
        "status": "case600_official_input_identified_excel_output_details_cached_values_extracted_no_final_validation_claim",
        "case_identifier": "600",
        "source_manifest": manifest,
        "excel_cached_metrics": metrics,
        "reference_screening": comparison,
        "compatibility_classification": metadata.get("compatibility_classification", {}),
        "claim_status": metadata.get("claims", {}),
        "final_clause_7_2_validation_claimed": False,
        "release_blockers": [
            "execute or reproduce the Excel macro calculation in an Excel-enabled environment, or prove cached workbook values are current after input import",
            "map Input_ISO_52016-1_v2.40_BESTEST600 and DRYCOLD climatic data into the neutral case schema without lossy direct/diffuse solar collapse",
            "rerun external Code.txt with the exact workbook input basis",
            "decide whether validation target is ISO 52016-1:2017 Tables 28-34 or EPB Center v3.00 corrected workbook outputs",
            "extend the same pipeline to cases 640, 900, 940, 600FF, and 900FF",
        ],
        "next_step": "v0.71_case600_excel_v3_cached_output_to_external_code_exact_input_mapping",
    }


summarize_external_code_case600_official_input_or_excel_macro_output_details_v0_70.__doc__ = _doc(
    "Summarize v0.70 official input identification and cached Excel Output_details extraction for Case 600.",
    "ISO52016_PROC_7_2_CASE600_OFFICIAL_INPUT_OR_EXCEL_OUTPUT_DETAILS_SUMMARY_V070",
    "summary = manifest + cached_metrics + reference_screening + claim blockers.",
    "dict[str, object] v0.70 summary",
    "tests/test_external_code_case600_official_input_or_excel_macro_output_details.py::test_summary_records_cached_extraction_and_next_step",
    "The summary is a validation-preparation artifact and not a final pass/fail verification report.",
    "summarize_external_code_case600_official_input_or_excel_macro_output_details_v0_70()['case_identifier']",
    "'600'",
)


def write_external_code_case600_official_input_or_excel_macro_output_details_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    if not isinstance(file_stem, str) or not file_stem.strip():
        raise ValueError("file_stem must be a non-empty string")
    summary_map = dict(_as_mapping(summary, "summary"))
    out = Path(output_dir)
    out.mkdir(parents=True, exist_ok=True)
    json_path = out / f"{file_stem}.json"
    md_path = out / f"{file_stem}.md"
    json_path.write_text(json.dumps(summary_map, indent=2, ensure_ascii=False), encoding="utf-8")
    metrics = _as_mapping(summary_map.get("excel_cached_metrics", {}), "excel_cached_metrics")
    manifest = _as_mapping(summary_map.get("source_manifest", {}), "source_manifest")
    rows = _as_mapping(summary_map.get("reference_screening", {}), "reference_screening").get("comparison_rows", [])
    lines = [
        f"# {summary_map.get('package_version', PACKAGE_VERSION)}",
        "",
        f"Status: `{summary_map.get('status')}`",
        f"Case identifier: `{summary_map.get('case_identifier')}`",
        f"Final Clause 7.2 validation claimed: `{summary_map.get('final_clause_7_2_validation_claimed')}`",
        "",
        "## Source manifest",
        f"- Archive: `{manifest.get('source_archive')}`",
        f"- Workbook member: `{manifest.get('source_archive_member')}`",
        f"- Input file: `{manifest.get('input_file_name')}`",
        f"- Climate file: `{manifest.get('climate_file_name')}`",
        f"- Climate ID: `{manifest.get('climate_identifier')}`",
        f"- Macro execution status: `{manifest.get('macro_execution_status')}`",
        "",
        "## Cached Output_details metrics",
        f"- Annual heating: `{metrics.get('annual_heating_need_kwh')}` kWh",
        f"- Annual cooling: `{metrics.get('annual_cooling_need_kwh')}` kWh",
        f"- Peak heating: `{metrics.get('peak_heating_kw')}` kW at `{metrics.get('peak_heating_time')}`",
        f"- Peak cooling: `{metrics.get('peak_cooling_kw')}` kW at `{metrics.get('peak_cooling_time')}`",
        "",
        "## Clause 7.2 reference screening",
        "| Metric | Excel cached | ISO 2017 reference | Difference | Relative % | Classification |",
        "|---|---:|---:|---:|---:|---|",
    ]
    if isinstance(rows, list):
        for row in rows:
            if isinstance(row, Mapping):
                rel = row.get("relative_difference_percent")
                rel_text = "" if rel is None else f"{float(rel):.3f}"
                lines.append(
                    f"| {row.get('metric_id')} | {float(row.get('excel_cached_value')):.3f} | {float(row.get('reference_value')):.3f} | {float(row.get('difference')):.3f} | {rel_text} | {row.get('classification')} |"
                )
    lines.extend([
        "",
        "## Release blockers",
    ])
    for item in summary_map.get("release_blockers", []):
        lines.append(f"- {item}")
    md_path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}


write_external_code_case600_official_input_or_excel_macro_output_details_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for the v0.70 Case 600 official-input / cached Excel Output_details extraction summary.",
    "ISO52016_PROC_7_2_WRITE_CASE600_OFFICIAL_INPUT_OR_EXCEL_OUTPUT_DETAILS_REPORT_V070",
    "report_files = serialize(summary) as JSON and Markdown.",
    "dict[str, str] paths for json and markdown reports",
    "tests/test_external_code_case600_official_input_or_excel_macro_output_details.py::test_write_v070_report_files",
    "Report writing does not validate or recalculate workbook formulas or macros.",
    "'json' in write_external_code_case600_official_input_or_excel_macro_output_details_report_files(summarize_external_code_case600_official_input_or_excel_macro_output_details_v0_70(), '/tmp', 'x')",
    "True",
)
