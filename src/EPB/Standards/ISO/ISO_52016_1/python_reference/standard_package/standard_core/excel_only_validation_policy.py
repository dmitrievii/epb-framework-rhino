"""Excel-only validation source policy and neutral extraction schema for ISO 52016-1."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.72_excel_tables_only_validation_source_policy_and_neutral_schema"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "excel_only_validation_policy_v072.json"


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def _as_list(value: Any, name: str) -> list[Any]:
    if not isinstance(value, list):
        raise ValueError(f"{name} must be a list")
    return value


def _doc(summary: str, audit_id: str, mathematical_form: str, returns: str, tests: str, limitations: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.2 and 7.3, with supporting extraction from Clauses 6.3, 6.5 and 6.6 workbook tables
        Annex: None
        Equation/Table: Excel validation source-policy and neutral extraction schema, not a thermal equation
        Audit ID: {audit_id}
        Normative status: validation support procedure / source-control policy

    Mathematical form:
        {mathematical_form}

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed validation-source metadata
            Meaning: Optional override for v0.72 Excel-only validation policy metadata.
            Valid range: None or mapping compatible with data/excel_only_validation_policy_v072.json.
            Source: caller or package data file.
        summary:
            Type: dict[str, object]
            Unit: mixed validation metadata
            Meaning: Summary returned by summarize_excel_only_validation_policy_v0_72.
            Valid range: Mapping returned by this module.
            Source: this module.
        output_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Destination directory for JSON and Markdown reports.
            Valid range: Writable directory path.
            Source: caller.
        file_stem:
            Type: str
            Unit: filename stem
            Meaning: Report filename stem without extension.
            Valid range: Non-empty filename-compatible string.
            Source: caller.

    Returns:
        Type: {returns}
        Unit: dimensionless policy/status metadata, workbook sheet names, kWh, kW, and path strings
        Meaning: Excel source manifest, neutral extraction schema, validation workflow, Code.txt deprecation status, or report paths.

    Assumptions:
        - Excel input and calculation workbooks are now the active validation evidence family.
        - Code.txt is retained only as historical metadata from v0.67 to v0.71 and is not used for validation in v0.72 and later.
        - Xlsx input workbooks are input datasets only; xlsm calculation workbooks or calculated workbook archives provide output evidence.
        - Cached Excel outputs are allowed as screening targets only until macro execution or recalculation state is explicitly documented.

    Sign convention:
        - Excel annual heating and cooling energy needs are stored as positive kWh values.
        - Peak loads are stored as positive magnitudes unless the workbook cell itself is retained as signed output.
        - Delta comparisons are intended as Python minus Excel.

    Unit convention:
        - Energy needs are kWh.
        - Loads are kW or W as stated in metric names.
        - Temperatures are °C.
        - Irradiance and irradiation inputs keep workbook units and are normalized during extraction.

    Applicability:
        - Applies to validation planning and source-control for uploaded ISO 52016-1 Excel workbooks.
        - Applies before detailed table extraction and numerical comparison.
        - Applies to single-zone and later multizone workbook families, but v0.72 only records the policy and schema.

    Limitations:
        - {limitations}
        - This module does not execute Excel VBA macros.
        - This module does not read or recalculate workbook formulas.
        - Final Clause 7.2 verification is not claimed.
        - No legal compliance or certification is claimed.

    Raises:
        ValueError: If required metadata, schema objects, or report filenames are invalid.
        OSError: If report files cannot be written.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - v0_72_excel_only_validation_source_policy

    Implementation notes:
        - This module intentionally supersedes the Code.txt route without deleting historical reports.
        - Future numerical validation must compare package outputs to Excel Output_t, Output_m, Method_output, or Output_details.
    """


def load_excel_only_validation_policy_metadata_v0_72() -> dict[str, Any]:
    path = _data_path()
    if not path.exists():
        return {
            "package_version": PACKAGE_VERSION,
            "standard": STANDARD_NAME,
            "standard_version": STANDARD_VERSION,
            "status": "metadata_file_not_yet_written_runtime_fallback",
            "claims": {
                "code_txt_used_for_validation": False,
                "excel_tables_used_for_validation": True,
                "final_clause_7_2_validation_claimed": False,
                "legal_certification": False,
            },
        }
    return json.loads(path.read_text(encoding="utf-8"))


load_excel_only_validation_policy_metadata_v0_72.__doc__ = _doc(
    "Load v0.72 metadata declaring Excel tables as the active validation source and Code.txt as ignored.",
    "ISO52016_PROC_7_2_EXCEL_ONLY_VALIDATION_POLICY_METADATA_V072",
    "metadata = JSON(data/excel_only_validation_policy_v072.json).",
    "dict[str, object] metadata",
    "tests/test_excel_only_validation_policy.py::test_metadata_declares_excel_tables_active_and_code_txt_ignored",
    "The metadata records source policy only and does not prove numerical equivalence.",
    "load_excel_only_validation_policy_metadata_v0_72()['claims']['code_txt_used_for_validation']",
    "False",
)


def build_excel_only_source_manifest_7_2(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    metadata = load_excel_only_validation_policy_metadata_v0_72() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    source_manifest = _as_mapping(metadata.get("source_manifest", {}), "source_manifest")
    active_sources = _as_list(source_manifest.get("active_sources", []), "active_sources")
    ignored_sources = _as_list(source_manifest.get("ignored_sources", []), "ignored_sources")
    role_counts: dict[str, int] = {}
    for item in active_sources:
        if isinstance(item, Mapping):
            role = str(item.get("role", "unknown"))
            role_counts[role] = role_counts.get(role, 0) + 1
    return {
        "audit_id": "ISO52016_PROC_7_2_EXCEL_ONLY_SOURCE_MANIFEST",
        "status": "excel_sources_registered_code_txt_ignored",
        "active_source_count": len(active_sources),
        "ignored_source_count": len(ignored_sources),
        "role_counts": role_counts,
        "active_sources": active_sources,
        "ignored_sources": ignored_sources,
        "code_txt_used_for_validation": False,
    }


build_excel_only_source_manifest_7_2.__doc__ = _doc(
    "Build the active Excel source manifest and ignored-source register for validation.",
    "ISO52016_PROC_7_2_EXCEL_ONLY_SOURCE_MANIFEST",
    "manifest = active Excel sources + ignored Code.txt source + role counts.",
    "dict[str, object] source manifest",
    "tests/test_excel_only_validation_policy.py::test_source_manifest_has_active_excel_sources_and_ignored_code_txt",
    "The manifest records intended validation roles but does not inspect workbook cells in this version.",
    "build_excel_only_source_manifest_7_2()['code_txt_used_for_validation']",
    "False",
)


def build_excel_only_neutral_extraction_schema_7_2(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    metadata = load_excel_only_validation_policy_metadata_v0_72() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    schema = dict(_as_mapping(metadata.get("neutral_extraction_schema", {}), "neutral_extraction_schema"))
    required = [
        "source_register", "method_input", "geometry", "ground_floor", "constructions_or_elements",
        "hourly_profiles", "climate_hourly", "reference_outputs", "comparison_results", "discrepancy_log",
    ]
    sections = _as_mapping(schema.get("sections", {}), "sections")
    missing = [key for key in required if key not in sections]
    return {
        "audit_id": "ISO52016_PROC_7_2_EXCEL_ONLY_NEUTRAL_EXTRACTION_SCHEMA",
        "status": "schema_ready" if not missing else "schema_missing_required_sections",
        "schema_id": schema.get("schema_id"),
        "root_keys_order": schema.get("root_keys_order", []),
        "required_sections": required,
        "missing_required_sections": missing,
        "sections": sections,
        "intended_reference_output_sheets": ["Output_t", "Output_m", "Method_output", "Output_details"],
    }


build_excel_only_neutral_extraction_schema_7_2.__doc__ = _doc(
    "Build the neutral extraction schema for mapping Excel input and output sheets to package validation cases.",
    "ISO52016_PROC_7_2_EXCEL_ONLY_NEUTRAL_EXTRACTION_SCHEMA",
    "schema = ordered neutral sections + workbook sheet-to-section mapping + required-section check.",
    "dict[str, object] neutral extraction schema",
    "tests/test_excel_only_validation_policy.py::test_neutral_schema_contains_inputs_climate_outputs_and_discrepancy_log",
    "The schema is a contract for later extraction; it does not contain full row-level workbook data yet.",
    "build_excel_only_neutral_extraction_schema_7_2()['status']",
    "'schema_ready'",
)


def build_excel_only_validation_workflow_7_2(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    metadata = load_excel_only_validation_policy_metadata_v0_72() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    workflow = _as_list(metadata.get("validation_workflow", []), "validation_workflow")
    next_steps = [item for item in workflow if isinstance(item, Mapping) and item.get("status") == "next"]
    blocked = [item for item in workflow if isinstance(item, Mapping) and str(item.get("status", "")).startswith("blocked")]
    return {
        "audit_id": "ISO52016_PROC_7_2_EXCEL_ONLY_VALIDATION_WORKFLOW",
        "status": "workflow_defined_excel_tables_first",
        "workflow": workflow,
        "next_step_count": len(next_steps),
        "blocked_step_count": len(blocked),
        "next_step": metadata.get("next_step"),
    }


build_excel_only_validation_workflow_7_2.__doc__ = _doc(
    "Build the Excel-only validation workflow from source registration through discrepancy classification.",
    "ISO52016_PROC_7_2_EXCEL_ONLY_VALIDATION_WORKFLOW",
    "workflow = sequential validation steps with ready/next/blocked statuses.",
    "dict[str, object] validation workflow",
    "tests/test_excel_only_validation_policy.py::test_validation_workflow_blocks_comparison_until_schema_extraction",
    "The workflow is procedural metadata and does not perform the comparison.",
    "build_excel_only_validation_workflow_7_2()['next_step']",
    "'v0.73_case600_excel_table_neutral_schema_extraction_and_cached_output_comparison'",
)


def assess_code_txt_deprecation_status_v0_72(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    metadata = load_excel_only_validation_policy_metadata_v0_72() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    decision = _as_mapping(metadata.get("decision_record", {}), "decision_record")
    ignored = _as_list(_as_mapping(metadata.get("source_manifest", {}), "source_manifest").get("ignored_sources", []), "ignored_sources")
    return {
        "audit_id": "ISO52016_PROC_7_2_CODE_TXT_DEPRECATION_STATUS_V072",
        "status": "code_txt_ignored_for_validation",
        "effective_from_version": decision.get("effective_from_version"),
        "user_instruction": decision.get("user_instruction"),
        "ignored_sources": ignored,
        "code_txt_used_for_validation": False,
        "external_code_adapter_active": False,
        "historical_reports_retained": True,
    }


assess_code_txt_deprecation_status_v0_72.__doc__ = _doc(
    "Assess and report that Code.txt is deprecated as a validation source from v0.72 onward.",
    "ISO52016_PROC_7_2_CODE_TXT_DEPRECATION_STATUS_V072",
    "code_txt_active = False; historical_reports_retained = True.",
    "dict[str, object] deprecation status",
    "tests/test_excel_only_validation_policy.py::test_code_txt_deprecation_status_is_explicit_and_non_destructive",
    "Historical v0.67-v0.71 reports remain in the package but are no longer active validation evidence.",
    "assess_code_txt_deprecation_status_v0_72()['external_code_adapter_active']",
    "False",
)


def summarize_excel_only_validation_policy_v0_72(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    metadata = load_excel_only_validation_policy_metadata_v0_72() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return {
        "package_version": PACKAGE_VERSION,
        "standard": STANDARD_NAME,
        "standard_version": STANDARD_VERSION,
        "status": metadata.get("status"),
        "decision_record": metadata.get("decision_record", {}),
        "source_manifest": build_excel_only_source_manifest_7_2(metadata),
        "sheet_role_map": metadata.get("sheet_role_map", {}),
        "neutral_extraction_schema": build_excel_only_neutral_extraction_schema_7_2(metadata),
        "validation_workflow": build_excel_only_validation_workflow_7_2(metadata),
        "code_txt_deprecation_status": assess_code_txt_deprecation_status_v0_72(metadata),
        "case600_cached_excel_reference_target": metadata.get("case600_cached_excel_reference_target", {}),
        "discrepancy_taxonomy": metadata.get("discrepancy_taxonomy", []),
        "claims": metadata.get("claims", {}),
        "final_clause_7_2_validation_claimed": False,
        "next_step": metadata.get("next_step"),
    }


summarize_excel_only_validation_policy_v0_72.__doc__ = _doc(
    "Summarize the v0.72 Excel-only validation policy, source manifest, neutral schema, workflow, and Code.txt deprecation.",
    "ISO52016_PROC_7_2_EXCEL_ONLY_VALIDATION_POLICY_SUMMARY_V072",
    "summary = policy + source_manifest + neutral_schema + workflow + deprecation_status + cached target outputs.",
    "dict[str, object] v0.72 Excel-only validation summary",
    "tests/test_excel_only_validation_policy.py::test_summary_preserves_case600_cached_excel_target_and_next_step",
    "The summary does not claim that cached workbook outputs equal macro-recalculated outputs.",
    "summarize_excel_only_validation_policy_v0_72()['claims']['excel_tables_used_for_validation']",
    "True",
)


def write_excel_only_validation_policy_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    if not isinstance(file_stem, str) or not file_stem.strip():
        raise ValueError("file_stem must be a non-empty string")
    summary_map = dict(_as_mapping(summary, "summary"))
    out = Path(output_dir)
    out.mkdir(parents=True, exist_ok=True)
    json_path = out / f"{file_stem}.json"
    md_path = out / f"{file_stem}.md"
    json_path.write_text(json.dumps(summary_map, indent=2, ensure_ascii=False), encoding="utf-8")
    source_manifest = _as_mapping(summary_map.get("source_manifest", {}), "source_manifest")
    schema = _as_mapping(summary_map.get("neutral_extraction_schema", {}), "neutral_extraction_schema")
    workflow = _as_mapping(summary_map.get("validation_workflow", {}), "validation_workflow")
    deprecation = _as_mapping(summary_map.get("code_txt_deprecation_status", {}), "code_txt_deprecation_status")
    target = _as_mapping(summary_map.get("case600_cached_excel_reference_target", {}), "case600_cached_excel_reference_target")
    lines = [
        f"# {summary_map.get('package_version', PACKAGE_VERSION)}",
        "",
        f"Status: `{summary_map.get('status')}`",
        f"Final Clause 7.2 validation claimed: `{summary_map.get('final_clause_7_2_validation_claimed')}`",
        "",
        "## Validation source policy",
        f"- Excel tables used for validation: `{_as_mapping(summary_map.get('claims', {}), 'claims').get('excel_tables_used_for_validation')}`",
        f"- Code.txt used for validation: `{deprecation.get('code_txt_used_for_validation')}`",
        f"- External code adapter active: `{deprecation.get('external_code_adapter_active')}`",
        "",
        "## Source manifest",
        f"- Active source count: `{source_manifest.get('active_source_count')}`",
        f"- Ignored source count: `{source_manifest.get('ignored_source_count')}`",
        "",
        "| Role | Count |",
        "|---|---:|",
    ]
    for role, count in dict(source_manifest.get("role_counts", {})).items():
        lines.append(f"| {role} | {count} |")
    lines.extend([
        "",
        "## Neutral extraction schema",
        f"- Schema ID: `{schema.get('schema_id')}`",
        f"- Status: `{schema.get('status')}`",
        f"- Missing required sections: `{schema.get('missing_required_sections')}`",
        f"- Reference output sheets: `{', '.join(schema.get('intended_reference_output_sheets', []))}`",
        "",
        "## Case 600 cached Excel target retained for screening",
        f"- Source: `{target.get('source_version')}`",
        f"- Annual heating: `{target.get('annual_heating_need_kwh')}` kWh",
        f"- Annual cooling: `{target.get('annual_cooling_need_kwh')}` kWh",
        "",
        "## Workflow",
        f"- Next-step count: `{workflow.get('next_step_count')}`",
        f"- Blocked-step count: `{workflow.get('blocked_step_count')}`",
        f"- Next version: `{workflow.get('next_step')}`",
        "",
        "## Next step",
        f"`{summary_map.get('next_step')}`",
    ])
    md_path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}


write_excel_only_validation_policy_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for the v0.72 Excel-only validation policy summary.",
    "ISO52016_PROC_7_2_WRITE_EXCEL_ONLY_VALIDATION_POLICY_REPORT_V072",
    "report_files = serialize(summary) as JSON and Markdown.",
    "dict[str, str] paths for JSON and Markdown reports",
    "tests/test_excel_only_validation_policy.py::test_write_excel_only_validation_policy_report_files",
    "Report writing does not execute macros or compare numerical outputs.",
    "'json' in write_excel_only_validation_policy_report_files(summarize_excel_only_validation_policy_v0_72(), '/tmp', 'x')",
    "True",
)
