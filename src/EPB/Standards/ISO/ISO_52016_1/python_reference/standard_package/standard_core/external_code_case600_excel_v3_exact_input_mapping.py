"""Case 600 Excel v3.00 cached-output basis to external Code.txt exact-input mapping."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.71_case600_excel_v3_cached_output_to_external_code_exact_input_mapping"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "external_code_case600_excel_v3_exact_input_mapping_v071.json"


def _doc(summary: str, audit_id: str, mathematical_form: str, returns: str, tests: str, limitations: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.2 and 7.3, with input fields linked to Tables 14, 16, 17 and 18
        Annex: None
        Equation/Table: Case 600 validation-input mapping procedure, not a thermal equation
        Audit ID: {audit_id}
        Normative status: validation support procedure / external-code adapter

    Mathematical form:
        {mathematical_form}

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed validation/input metadata
            Meaning: Optional override for v0.71 extracted Excel-v3 input-basis metadata.
            Valid range: None or mapping compatible with data/external_code_case600_excel_v3_exact_input_mapping_v071.json.
            Source: caller or package data file.
        summary:
            Type: dict[str, object]
            Unit: mixed validation metadata
            Meaning: Summary returned by summarize_case600_excel_v3_to_external_code_exact_input_mapping_v0_71.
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
        Unit: mixed units including m², m³, W, W/m², W/(m²·K), kWh, W/m² time-series hashes, status strings, or report paths
        Meaning: Excel-v3 input manifest, external-Code.txt payload contract, exactness assessment, or report files.

    Assumptions:
        - The v3.00 EPB Center BESTEST600 / DRYCOLD input files are the intended reference basis for the next external-code comparison.
        - The package records extracted values and hashes from the workbook input basis; it does not execute Excel VBA.
        - The external Code.txt input contract is inspected as submitted, including its hard-coded window g-value and class-based construction heat-capacity handling.
        - The v0.71 mapping is considered exact at source-extraction level but not executable as an exact external-code comparison until Code.txt exposes all required Excel-v3 parameters.

    Sign convention:
        - Excel available cooling capacity is recorded as a positive capacity.
        - Code.txt uses negative cooling load / lower clipping bound; the adapter therefore records the sign conversion as a non-blocking mapping note.
        - Heating and cooling annual target values are stored as positive energy needs.

    Unit convention:
        - Hourly ventilation from Input_p is extracted in l/(s·m²) and mapped to Code.txt m³/(h·m²) by multiplying by 3.6.
        - Temperatures are °C.
        - Irradiance summaries are W/m² time series with Wh/m²-equivalent annual sums.
        - Construction resistances are m²·K/W and areal heat capacities are J/(m²·K).

    Applicability:
        - Applies to Case 600 validation preparation using the EPB Center v3.00 workbook basis.
        - Applies before external Code.txt is patched and rerun with exact workbook parameters.
        - Applies only to single-zone BESTEST600 mapping in this version.

    Limitations:
        - {limitations}
        - The module does not run the external code and does not run Excel VBA macros.
        - Final Clause 7.2 verification is not claimed.
        - No legal compliance or certification is claimed.

    Raises:
        ValueError: If required metadata, mapping objects, or report filenames are invalid.
        OSError: If report files cannot be written.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - v0_71_case600_excel_v3_input_mapping_blocker_detection

    Implementation notes:
        - This function must not silently patch the submitted external Code.txt.
        - Blocking mismatches are reported explicitly instead of being hidden by tolerance bands.
    """


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def _as_list(value: Any, name: str) -> list[Any]:
    if not isinstance(value, list):
        raise ValueError(f"{name} must be a list")
    return value


def load_case600_excel_v3_exact_input_mapping_metadata_v0_71() -> dict[str, Any]:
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
                "external_code_exact_input_comparison_allowed": False,
                "legal_certification": False,
            },
        }
    return json.loads(path.read_text(encoding="utf-8"))


load_case600_excel_v3_exact_input_mapping_metadata_v0_71.__doc__ = _doc(
    "Load v0.71 extracted Case 600 Excel-v3 input-basis metadata and external-Code.txt mapping assessment.",
    "ISO52016_PROC_7_2_CASE600_EXCEL_V3_EXACT_INPUT_MAPPING_METADATA_V071",
    "metadata = JSON(data/external_code_case600_excel_v3_exact_input_mapping_v071.json).",
    "dict[str, object] metadata",
    "tests/test_external_code_case600_excel_v3_exact_input_mapping.py::test_metadata_loads_case600_excel_v3_mapping",
    "The metadata contains summaries and hashes rather than full 8760-hour arrays.",
    "load_case600_excel_v3_exact_input_mapping_metadata_v0_71()['case_identifier']",
    "'600'",
)


def build_case600_excel_v3_input_source_manifest_7_2(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    metadata = load_case600_excel_v3_exact_input_mapping_metadata_v0_71() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    source = _as_mapping(metadata.get("source_register", {}), "source_register")
    method = _as_mapping(metadata.get("method_input_values", {}), "method_input_values")
    return {
        "audit_id": "ISO52016_PROC_7_2_CASE600_EXCEL_V3_INPUT_SOURCE_MANIFEST",
        "status": "excel_v3_case600_input_sources_identified_and_hashed",
        "case_identifier": metadata.get("case_identifier", "600"),
        "source_archive": source.get("source_archive"),
        "input_workbook": source.get("input_workbook"),
        "climate_workbook": source.get("climate_workbook"),
        "calculated_workbook": source.get("calculated_workbook"),
        "input_workbook_sha256": source.get("input_workbook_sha256"),
        "climate_workbook_sha256": source.get("climate_workbook_sha256"),
        "input_version": method.get("input_version"),
        "input_case_id": method.get("case_id"),
        "useful_floor_area_m2": method.get("useful_floor_area_m2"),
        "air_volume_m3": method.get("air_volume_m3"),
        "ready_for_exact_external_code_rerun": False,
    }


build_case600_excel_v3_input_source_manifest_7_2.__doc__ = _doc(
    "Build the source manifest for the v3.00 Case 600 input workbook and DRYCOLD climate workbook.",
    "ISO52016_PROC_7_2_CASE600_EXCEL_V3_INPUT_SOURCE_MANIFEST",
    "manifest = selected workbook paths + SHA-256 hashes + Method_input fields.",
    "dict[str, object] manifest",
    "tests/test_external_code_case600_excel_v3_exact_input_mapping.py::test_source_manifest_identifies_v3_case600_input_and_climate",
    "The manifest identifies the source input basis but does not prove external-code numerical equivalence.",
    "build_case600_excel_v3_input_source_manifest_7_2()['input_case_id']",
    "'BEST600'",
)


def build_case600_excel_v3_to_external_code_payload_contract_7_3(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    metadata = load_case600_excel_v3_exact_input_mapping_metadata_v0_71() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    contract = dict(_as_mapping(metadata.get("external_code_payload_contract", {}), "external_code_payload_contract"))
    contract["audit_id"] = "ISO52016_PROC_7_3_CASE600_EXCEL_V3_TO_EXTERNAL_CODE_PAYLOAD_CONTRACT"
    contract["status"] = "payload_contract_mapped_but_not_exactly_executable_without_code_patch"
    contract["case_identifier"] = metadata.get("case_identifier", "600")
    contract["external_code_exact_input_comparison_allowed"] = False
    contract["required_patch_classes"] = [
        "window_g_value_parameterization",
        "layer_derived_areal_heat_capacity_parameterization",
    ]
    return contract


build_case600_excel_v3_to_external_code_payload_contract_7_3.__doc__ = _doc(
    "Build the Code.txt runtime payload contract for the extracted Excel v3.00 Case 600 input basis.",
    "ISO52016_PROC_7_3_CASE600_EXCEL_V3_TO_EXTERNAL_CODE_PAYLOAD_CONTRACT",
    "payload_contract = runtime_injections + building_energy_profile_mapping + zone_elements_mapping + ground_properties_mapping.",
    "dict[str, object] external-code payload contract",
    "tests/test_external_code_case600_excel_v3_exact_input_mapping.py::test_payload_contract_records_runtime_injections_and_required_patches",
    "The contract is not an executed payload; full arrays are represented by workbook-derived hashes and source references.",
    "build_case600_excel_v3_to_external_code_payload_contract_7_3()['case_identifier']",
    "'600'",
)


def assess_case600_excel_v3_external_code_exactness_7_3(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    metadata = load_case600_excel_v3_exact_input_mapping_metadata_v0_71() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    assessment = dict(_as_mapping(metadata.get("exactness_assessment", {}), "exactness_assessment"))
    blockers = _as_list(assessment.get("blocking_mismatches", []), "blocking_mismatches")
    blocker_fields = [str(item.get("field")) for item in blockers if isinstance(item, Mapping)]
    return {
        "audit_id": "ISO52016_PROC_7_3_CASE600_EXCEL_V3_EXTERNAL_CODE_EXACTNESS_ASSESSMENT",
        "status": "exact_input_mapping_blocked_by_external_code_contract_mismatches" if blockers else "exact_input_mapping_ready_for_external_code_rerun",
        "case_identifier": metadata.get("case_identifier", "600"),
        "source_input_extracted": bool(assessment.get("source_input_extracted")),
        "hourly_profile_rows_extracted": assessment.get("hourly_profile_rows_extracted"),
        "hourly_climate_rows_extracted": assessment.get("hourly_climate_rows_extracted"),
        "direct_external_code_rerun_allowed": bool(assessment.get("direct_external_code_rerun_allowed")),
        "blocking_mismatch_count": len(blockers),
        "blocking_mismatch_fields": blocker_fields,
        "blocking_mismatches": blockers,
        "non_blocking_mapping_notes": assessment.get("non_blocking_mapping_notes", []),
        "reason": assessment.get("reason"),
        "final_clause_7_2_validation_claimed": False,
    }


assess_case600_excel_v3_external_code_exactness_7_3.__doc__ = _doc(
    "Assess whether the extracted Excel v3.00 Case 600 input basis can be run through submitted Code.txt without parameter loss.",
    "ISO52016_PROC_7_3_CASE600_EXCEL_V3_EXTERNAL_CODE_EXACTNESS_ASSESSMENT",
    "exact = source_extracted and no blocking_mismatches; rerun_allowed = exact and explicit user/runner request.",
    "dict[str, object] exactness assessment",
    "tests/test_external_code_case600_excel_v3_exact_input_mapping.py::test_exactness_assessment_blocks_direct_rerun_until_code_contract_is_patched",
    "The assessment is static; it does not alter Code.txt or perform a numerical simulation.",
    "assess_case600_excel_v3_external_code_exactness_7_3()['direct_external_code_rerun_allowed']",
    "False",
)


def summarize_case600_excel_v3_to_external_code_exact_input_mapping_v0_71(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    metadata = load_case600_excel_v3_exact_input_mapping_metadata_v0_71() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return {
        "package_version": PACKAGE_VERSION,
        "standard": STANDARD_NAME,
        "standard_version": STANDARD_VERSION,
        "status": metadata.get("status"),
        "case_identifier": metadata.get("case_identifier", "600"),
        "source_manifest": build_case600_excel_v3_input_source_manifest_7_2(metadata),
        "method_input_values": metadata.get("method_input_values", {}),
        "zone_element_mapping": metadata.get("zone_element_mapping", []),
        "hourly_profile_series_summary": metadata.get("hourly_profile_series_summary", {}),
        "climate_series_summary": metadata.get("climate_series_summary", {}),
        "payload_contract": build_case600_excel_v3_to_external_code_payload_contract_7_3(metadata),
        "exactness_assessment": assess_case600_excel_v3_external_code_exactness_7_3(metadata),
        "reference_output_target_from_v070_cached_excel": metadata.get("reference_output_target_from_v070_cached_excel", {}),
        "claim_status": metadata.get("claims", {}),
        "final_clause_7_2_validation_claimed": False,
        "next_step": metadata.get("next_step", "v0.72_patch_external_code_contract_for_excel_v3_exact_parameters_then_rerun_case600"),
    }


summarize_case600_excel_v3_to_external_code_exact_input_mapping_v0_71.__doc__ = _doc(
    "Summarize v0.71 Case 600 Excel-v3 cached-output/input basis to external Code.txt exact-input mapping.",
    "ISO52016_PROC_7_3_CASE600_EXCEL_V3_TO_EXTERNAL_CODE_EXACT_INPUT_MAPPING_SUMMARY_V071",
    "summary = source_manifest + payload_contract + exactness_assessment + cached Excel target outputs.",
    "dict[str, object] v0.71 mapping summary",
    "tests/test_external_code_case600_excel_v3_exact_input_mapping.py::test_summary_contains_reference_output_target_and_next_step",
    "The summary blocks final comparison until submitted Code.txt is patched or wrapped to accept exact Excel parameters.",
    "summarize_case600_excel_v3_to_external_code_exact_input_mapping_v0_71()['case_identifier']",
    "'600'",
)


def write_case600_excel_v3_to_external_code_exact_input_mapping_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    if not isinstance(file_stem, str) or not file_stem.strip():
        raise ValueError("file_stem must be a non-empty string")
    summary_map = dict(_as_mapping(summary, "summary"))
    out = Path(output_dir)
    out.mkdir(parents=True, exist_ok=True)
    json_path = out / f"{file_stem}.json"
    md_path = out / f"{file_stem}.md"
    json_path.write_text(json.dumps(summary_map, indent=2, ensure_ascii=False), encoding="utf-8")
    manifest = _as_mapping(summary_map.get("source_manifest", {}), "source_manifest")
    exact = _as_mapping(summary_map.get("exactness_assessment", {}), "exactness_assessment")
    target = _as_mapping(summary_map.get("reference_output_target_from_v070_cached_excel", {}), "reference_output_target_from_v070_cached_excel")
    profile = _as_mapping(summary_map.get("hourly_profile_series_summary", {}), "hourly_profile_series_summary")
    climate = _as_mapping(summary_map.get("climate_series_summary", {}), "climate_series_summary")
    lines = [
        f"# {summary_map.get('package_version', PACKAGE_VERSION)}",
        "",
        f"Status: `{summary_map.get('status')}`",
        f"Case identifier: `{summary_map.get('case_identifier')}`",
        f"Final Clause 7.2 validation claimed: `{summary_map.get('final_clause_7_2_validation_claimed')}`",
        "",
        "## Source manifest",
        f"- Input workbook: `{manifest.get('input_workbook')}`",
        f"- Climate workbook: `{manifest.get('climate_workbook')}`",
        f"- Calculated workbook: `{manifest.get('calculated_workbook')}`",
        f"- Input SHA-256: `{manifest.get('input_workbook_sha256')}`",
        f"- Climate SHA-256: `{manifest.get('climate_workbook_sha256')}`",
        "",
        "## Extracted basis",
        f"- Useful floor area: `{manifest.get('useful_floor_area_m2')}` m²",
        f"- Air volume: `{manifest.get('air_volume_m3')}` m³",
        f"- Hourly profile rows: `{exact.get('hourly_profile_rows_extracted')}`",
        f"- Hourly climate rows: `{exact.get('hourly_climate_rows_extracted')}`",
        f"- Internal gains average: `{_as_mapping(profile.get('internal_gain_total_w_m2', {}), 'internal_gain_total_w_m2').get('mean')}` W/m²",
        f"- External temperature average: `{_as_mapping(climate.get('external_air_temperature_c', {}), 'external_air_temperature_c').get('mean')}` °C",
        "",
        "## Cached Excel v3.00 target output",
        f"- Annual heating: `{target.get('annual_heating_need_kwh')}` kWh",
        f"- Annual cooling: `{target.get('annual_cooling_need_kwh')}` kWh",
        "",
        "## Exactness assessment",
        f"- Direct external-code rerun allowed: `{exact.get('direct_external_code_rerun_allowed')}`",
        f"- Blocking mismatch count: `{exact.get('blocking_mismatch_count')}`",
        f"- Reason: {exact.get('reason')}",
        "",
        "| Field | Excel value | External-code value | Classification |",
        "|---|---:|---|---|",
    ]
    for item in exact.get("blocking_mismatches", []):
        if isinstance(item, Mapping):
            lines.append(f"| {item.get('field')} | {item.get('excel_value')} | {item.get('external_code_value')} | {item.get('classification')} |")
    lines.extend(["", "## Next step", f"`{summary_map.get('next_step')}`"])
    md_path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}


write_case600_excel_v3_to_external_code_exact_input_mapping_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for the v0.71 Case 600 Excel-v3 to external-code exact-input mapping summary.",
    "ISO52016_PROC_7_3_WRITE_CASE600_EXCEL_V3_TO_EXTERNAL_CODE_EXACT_INPUT_MAPPING_REPORT_V071",
    "report_files = serialize(summary) as JSON and Markdown.",
    "dict[str, str] paths for json and markdown reports",
    "tests/test_external_code_case600_excel_v3_exact_input_mapping.py::test_write_v071_report_files",
    "Report writing does not execute Code.txt or Excel macros.",
    "'json' in write_case600_excel_v3_to_external_code_exact_input_mapping_report_files(summarize_case600_excel_v3_to_external_code_exact_input_mapping_v0_71(), '/tmp', 'x')",
    "True",
)
