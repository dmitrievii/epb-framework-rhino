
"""BESTEST600 single-workbook validation-source route for ISO 52016-1.

This module registers the available BESTEST600 calculated workbook as the next Excel-only
validation source.  ``Code.txt`` is excluded from validation evidence.  The uploaded v2.30
BESTEST600 workbook is treated as an input package only, while the v3.00 calculated workbook
inside the supplied EPB Center archive is selected because it contains both inputs and cached outputs.
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.79_best600_v293_or_v230_single_workbook_route"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "best600_single_workbook_route_v079.json"


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def load_best600_single_workbook_route_metadata_v0_79() -> dict[str, Any]:
    """
    Summary:
        Load BESTEST600 single-workbook validation-source metadata for v0.79.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 calculation report and 7.2 hourly-method verification support
        Annex: None
        Equation/Table: BESTEST600 cached workbook route metadata
        Audit ID: ISO52016_PROC_7_2_BEST600_SINGLE_WORKBOOK_ROUTE_METADATA_V079
        Normative status: validation support metadata / cached workbook evidence register

    Mathematical form:
        metadata = JSON(data/best600_single_workbook_route_v079.json).

    Parameters:
        None.

    Returns:
        Type: dict[str, object]
        Unit: mixed validation metadata
        Meaning: Source selection, cached workbook targets, reference-table screening, claim gates, and limitations.

    Assumptions:
        - The v2.30 BESTEST600 workbook is input-only and does not contain final solver outputs.
        - The v3.00 calculated workbook in the EPB Center archive contains cached input/output data.
        - Excel/VBA is not executed by this module.
        - Code.txt is not used as validation evidence.

    Sign convention:
        Heating loads are positive. Cooling loads are stored as positive magnitudes in summary targets.

    Unit convention:
        Energy is kWh, loads are W when named as load_w, temperatures are °C, and metadata counts are dimensionless.

    Applicability:
        Applies only to the available BESTEST600 calculated workbook route registered in v0.79.

    Limitations:
        This loader does not execute the package solver and does not prove final ISO 52016-1 Clause 7.2 validation.

    Raises:
        OSError: If the metadata file cannot be read.
        json.JSONDecodeError: If the metadata file is malformed.
        ValueError: If the package version marker is unexpected.

    Examples:
        >>> load_best600_single_workbook_route_metadata_v0_79()["case_identifier"]
        '600'

    Tests:
        Unit tests: tests/test_best600_single_workbook_route.py.

    Implementation notes:
        The function is read-only and intentionally avoids opening the macro workbook.
    """
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if data.get("package_version") != PACKAGE_VERSION:
        raise ValueError("Unexpected package_version in v0.79 metadata")
    return data


def select_best600_single_workbook_source_v0_79(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Return the BESTEST600 workbook-source selection decision for v0.79.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 calculation report and 7.2 verification-case source control
        Annex: None
        Equation/Table: Validation source selection for BESTEST600
        Audit ID: ISO52016_PROC_7_2_BEST600_SINGLE_WORKBOOK_SOURCE_SELECTION_V079
        Normative status: validation support procedure / source register

    Mathematical form:
        selected_source = metadata.source_selection.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional metadata object already loaded by the caller.
            Valid range: Must contain source_selection when supplied.
            Source: load_best600_single_workbook_route_metadata_v0_79 or caller.

    Returns:
        Type: dict[str, object]
        Unit: dimensionless metadata
        Meaning: Reasoned decision selecting the available calculated workbook route and rejecting input-only workbooks as output references.

    Assumptions:
        The caller wants a single workbook containing both inputs and cached outputs whenever available.

    Sign convention:
        Not applicable.

    Unit convention:
        Not applicable; all fields are identifiers, booleans, and explanatory text.

    Applicability:
        Applies to BESTEST600 workbook-source selection only.

    Limitations:
        Source selection does not judge thermal-equation correctness.

    Raises:
        ValueError: If input_data is invalid or source_selection is missing.

    Examples:
        >>> select_best600_single_workbook_source_v0_79()["selected_source"]
        'v3_00_calculated_workbook_from_official_demo_archive'

    Tests:
        Unit tests: tests/test_best600_single_workbook_route.py.

    Implementation notes:
        This is a conservative route-selection gate, not a validation-pass function.
    """
    metadata = load_best600_single_workbook_route_metadata_v0_79() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return dict(_as_mapping(metadata.get("source_selection"), "source_selection"))


def extract_best600_cached_output_targets_v0_79(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Return cached BESTEST600 workbook output targets registered for comparison.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.4.2, 6.5.15 and 7.2 validation reporting support
        Annex: None
        Equation/Table: Cached Output_m / Output_details targets from BESTEST600 workbook
        Audit ID: ISO52016_PROC_7_2_BEST600_CACHED_OUTPUT_TARGETS_V079
        Normative status: validation support data extraction / cached workbook evidence

    Mathematical form:
        targets = metadata.cached_output_targets.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional metadata object already loaded by the caller.
            Valid range: Must contain cached_output_targets when supplied.
            Source: load_best600_single_workbook_route_metadata_v0_79 or caller.

    Returns:
        Type: dict[str, object]
        Unit: kWh, W, °C, and time identifiers
        Meaning: Annual energy, peak load, and annual temperature targets extracted from cached workbook values.

    Assumptions:
        Cached workbook values have not been recalculated by this package.

    Sign convention:
        Cooling peak is reported as a positive magnitude.

    Unit convention:
        Annual energy values are kWh and peak loads are W.

    Applicability:
        Applies to the selected BESTEST600 v3.00 calculated workbook route.

    Limitations:
        Does not include full hourly vector comparison in v0.79.

    Raises:
        ValueError: If input_data is invalid or cached_output_targets is missing.

    Examples:
        >>> round(extract_best600_cached_output_targets_v0_79()["annual_heating_need_kwh"], 3)
        5384.667

    Tests:
        Unit tests: tests/test_best600_single_workbook_route.py.

    Implementation notes:
        The full monthly table remains available in metadata.cached_workbook_outputs.
    """
    metadata = load_best600_single_workbook_route_metadata_v0_79() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return dict(_as_mapping(metadata.get("cached_output_targets"), "cached_output_targets"))


def compare_best600_clause72_reference_tables_screening_v0_79(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Return the BESTEST600 cached-workbook versus digitized Clause 7.2 reference-table screening comparison.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.2 hourly method verification cases
        Annex: None
        Equation/Table: Case 600 annual heating and cooling reference-table screening
        Audit ID: ISO52016_PROC_7_2_BEST600_REFERENCE_TABLE_SCREENING_V079
        Normative status: validation support screening / not final pass-fail validation

    Mathematical form:
        delta = cached_workbook_value - digitized_reference_value.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional v0.79 metadata object.
            Valid range: Must contain clause72_reference_table_screening when supplied.
            Source: load_best600_single_workbook_route_metadata_v0_79 or caller.

    Returns:
        Type: dict[str, object]
        Unit: kWh and percent where applicable
        Meaning: Screening-only annual heating/cooling deltas against digitized Clause 7.2 values.

    Assumptions:
        The v3.00 workbook basis is documented as not directly compatible with the ISO 52016-1:2017 reference-table basis.

    Sign convention:
        Differences are cached workbook minus digitized reference.

    Unit convention:
        Energy values are kWh; relative differences are percent.

    Applicability:
        Applies only to annual Case 600 screening rows available in the package metadata.

    Limitations:
        The result must not be used as final Clause 7.2 pass/fail validation.

    Raises:
        ValueError: If input_data is invalid or the screening block is missing.

    Examples:
        >>> compare_best600_clause72_reference_tables_screening_v0_79()["status"]
        'screening_only_not_final_pass_fail_validation'

    Tests:
        Unit tests: tests/test_best600_single_workbook_route.py.

    Implementation notes:
        Full validation requires exact basis alignment and multi-case comparison.
    """
    metadata = load_best600_single_workbook_route_metadata_v0_79() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return dict(_as_mapping(metadata.get("clause72_reference_table_screening"), "clause72_reference_table_screening"))


def assess_best600_single_workbook_validation_gate_v0_79(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Return conservative validation-claim gates for the BESTEST600 single-workbook route.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.2 hourly method verification cases and 8 compliance check guardrail
        Annex: None
        Equation/Table: BESTEST600 validation claim gate
        Audit ID: ISO52016_PROC_7_2_BEST600_SINGLE_WORKBOOK_VALIDATION_GATE_V079
        Normative status: validation guardrail / audit claim control

    Mathematical form:
        gate = metadata.claim_gates.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional v0.79 metadata object.
            Valid range: Must contain claim_gates when supplied.
            Source: load_best600_single_workbook_route_metadata_v0_79 or caller.

    Returns:
        Type: dict[str, object]
        Unit: boolean gates
        Meaning: Explicit permissions and prohibitions for wording of validation claims.

    Assumptions:
        Conservative claim gates are preferable to overstating validation status.

    Sign convention:
        Not applicable.

    Unit convention:
        All gates are boolean or explanatory metadata.

    Applicability:
        Applies to the BESTEST600 v0.79 route.

    Limitations:
        Does not evaluate solver outputs; it only controls permissible claims.

    Raises:
        ValueError: If input_data is invalid or claim_gates is missing.

    Examples:
        >>> assess_best600_single_workbook_validation_gate_v0_79()["final_multi_case_clause_7_2_validation_claim_allowed"]
        False

    Tests:
        Unit tests: tests/test_best600_single_workbook_route.py.

    Implementation notes:
        Final multi-case validation remains disabled until all required cases are executed and compared.
    """
    metadata = load_best600_single_workbook_route_metadata_v0_79() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return dict(_as_mapping(metadata.get("claim_gates"), "claim_gates"))


def summarize_best600_single_workbook_route_v0_79(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Build the v0.79 BESTEST600 single-workbook route summary.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 calculation report and 7.2 hourly-method verification support
        Annex: None
        Equation/Table: BESTEST600 single-workbook route summary
        Audit ID: ISO52016_PROC_7_2_BEST600_SINGLE_WORKBOOK_ROUTE_SUMMARY_V079
        Normative status: validation support summary / cached workbook evidence register

    Mathematical form:
        summary = {source_selection, workbook_source, input_basis, cached_output_targets, screening, gates, matrix}.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional v0.79 metadata object.
            Valid range: Must match the v0.79 schema when supplied.
            Source: load_best600_single_workbook_route_metadata_v0_79 or caller.

    Returns:
        Type: dict[str, object]
        Unit: mixed validation metadata
        Meaning: Concise report-ready summary of the BESTEST600 route and its limitations.

    Assumptions:
        Metadata values were extracted or registered upstream from the available Excel artifacts.

    Sign convention:
        Heating/cooling signs follow target field names.

    Unit convention:
        Units are explicit in field names or source metadata.

    Applicability:
        Applies only to the BESTEST600 v0.79 workbook route.

    Limitations:
        No Excel macro execution and no package time-loop execution are performed in v0.79.

    Raises:
        ValueError: If input_data is invalid.

    Examples:
        >>> summarize_best600_single_workbook_route_v0_79()["case_identifier"]
        '600'

    Tests:
        Unit tests: tests/test_best600_single_workbook_route.py.

    Implementation notes:
        Report writers call this function to avoid duplicating selection logic.
    """
    metadata = load_best600_single_workbook_route_metadata_v0_79() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return {
        "package_version": PACKAGE_VERSION,
        "standard": metadata.get("standard"),
        "standard_version": metadata.get("standard_version"),
        "case_identifier": metadata.get("case_identifier"),
        "case_label": metadata.get("case_label"),
        "status": "best600_single_workbook_cached_input_output_route_registered_solver_pending",
        "source_selection": select_best600_single_workbook_source_v0_79(metadata),
        "workbook_source": dict(_as_mapping(metadata.get("workbook_source"), "workbook_source")),
        "input_basis": dict(_as_mapping(metadata.get("input_basis"), "input_basis")),
        "cached_output_targets": extract_best600_cached_output_targets_v0_79(metadata),
        "clause72_reference_table_screening": compare_best600_clause72_reference_tables_screening_v0_79(metadata),
        "validation_status_matrix": list(metadata.get("validation_status_matrix", [])),
        "claim_gates": assess_best600_single_workbook_validation_gate_v0_79(metadata),
        "next_step": metadata.get("next_step"),
    }


def write_best600_single_workbook_route_report_files(summary: Mapping[str, Any], output_dir: str | Path, stem: str = "best600_single_workbook_route_v0_79") -> dict[str, str]:
    """
    Summary:
        Write JSON and Markdown reports for the BESTEST600 v0.79 single-workbook route.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 calculation report and 7.2 validation reporting support
        Annex: None
        Equation/Table: BESTEST600 v0.79 report writer
        Audit ID: ISO52016_PROC_7_2_WRITE_BEST600_SINGLE_WORKBOOK_ROUTE_REPORT_V079
        Normative status: validation support report writer

    Mathematical form:
        files = write_json(summary) + write_markdown(summary).

    Parameters:
        summary:
            Type: dict[str, object]
            Unit: mixed metadata
            Meaning: Report-ready BESTEST600 v0.79 summary.
            Valid range: Must be serializable to JSON.
            Source: summarize_best600_single_workbook_route_v0_79.
        output_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Directory where report files will be written.
            Valid range: Writable filesystem path.
            Source: caller.
        stem:
            Type: str
            Unit: filename stem
            Meaning: Filename prefix without extension.
            Valid range: Non-empty filename-safe string.
            Source: caller or default.

    Returns:
        Type: dict[str, str]
        Unit: filesystem paths
        Meaning: Paths to JSON and Markdown report files.

    Assumptions:
        The caller is allowed to create output_dir if it does not exist.

    Sign convention:
        Differences shown in the Markdown screening table are cached workbook minus reference.

    Unit convention:
        Markdown labels carry kWh, W, °C, and percent units where applicable.

    Applicability:
        Applies to v0.79 BESTEST600 reporting.

    Limitations:
        The report is validation-support documentation, not legal certification.

    Raises:
        OSError: If output files cannot be written.
        TypeError: If summary is not JSON serializable.

    Examples:
        >>> s = summarize_best600_single_workbook_route_v0_79()
        >>> isinstance(write_best600_single_workbook_route_report_files(s, 'reports'), dict)
        True

    Tests:
        Unit tests: tests/test_best600_single_workbook_route.py.

    Implementation notes:
        The Markdown report intentionally repeats the non-final validation gate.
    """
    out = Path(output_dir)
    out.mkdir(parents=True, exist_ok=True)
    summary_dict = dict(_as_mapping(summary, "summary"))
    json_path = out / f"{stem}.json"
    md_path = out / f"{stem}.md"
    json_path.write_text(json.dumps(summary_dict, indent=2, ensure_ascii=False), encoding="utf-8")
    targets = dict(_as_mapping(summary_dict.get("cached_output_targets"), "cached_output_targets"))
    screening = dict(_as_mapping(summary_dict.get("clause72_reference_table_screening"), "clause72_reference_table_screening"))
    rows = screening.get("comparison_rows", [])
    lines = [
        "# BESTEST600 single-workbook route — v0.79",
        "",
        f"Package version: `{summary_dict.get('package_version')}`",
        "",
        "## Source decision",
        "",
        f"Selected source: `{summary_dict.get('source_selection', {}).get('selected_source')}`",
        "",
        "The v2.30 BESTEST600 workbook is treated as input-only. The available v3.00 calculated workbook is registered as the single workbook containing both cached inputs and outputs.",
        "",
        "## Cached workbook targets",
        "",
        f"- Annual heating: {targets.get('annual_heating_need_kwh'):.6f} kWh",
        f"- Annual cooling: {targets.get('annual_cooling_need_kwh'):.6f} kWh",
        f"- Annual average operative temperature: {targets.get('annual_average_operative_temperature_c'):.6f} °C",
        f"- Peak heating: {targets.get('peak_heating_load_w'):.6f} W, {targets.get('peak_heating_month')} {targets.get('peak_heating_day')} hour {targets.get('peak_heating_hour')}",
        f"- Peak cooling magnitude: {targets.get('peak_cooling_load_w_magnitude'):.6f} W, {targets.get('peak_cooling_month')} {targets.get('peak_cooling_day')} hour {targets.get('peak_cooling_hour')}",
        "",
        "## Clause 7.2 screening",
        "",
        "Status: `screening_only_not_final_pass_fail_validation`",
        "",
        "| Metric | Cached workbook | Clause 7.2 reference | Difference | Relative difference |",
        "|---|---:|---:|---:|---:|",
    ]
    for row in rows:
        lines.append(
            f"| {row.get('metric_id')} | {row.get('cached_workbook_value'):.6f} | {row.get('digitized_clause72_reference_value'):.6f} | {row.get('difference_cached_minus_reference'):.6f} | {row.get('relative_difference_percent'):.3f} % |"
        )
    lines += [
        "",
        "## Claim gates",
        "",
        f"- BEST600 cached source registered: `{summary_dict.get('claim_gates', {}).get('best600_single_workbook_cached_source_claim_allowed')}`",
        f"- Package solver equivalence claim allowed: `{summary_dict.get('claim_gates', {}).get('best600_package_solver_equivalence_claim_allowed')}`",
        f"- Final multi-case Clause 7.2 claim allowed: `{summary_dict.get('claim_gates', {}).get('final_multi_case_clause_7_2_validation_claim_allowed')}`",
        "",
        "No Excel VBA macro execution, package time-loop equivalence, final multi-case Clause 7.2 validation, or legal certification is claimed in v0.79.",
    ]
    md_path.write_text("\n".join(lines)+"\n", encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}
