"""BESTEST600 v3.00 Output_details discrepancy root-cause analysis.

This module documents and tests the v0.81 selected-node-temperature discrepancy for
``DemoCalc_ISO_52016-1_v3.00_BEST600_DRYCOLD_2026-02-16.xlsm``.  The investigation
checks the two initial hypotheses named in the work item, layer-capacity distribution and
node mapping, and records the actual primary cause: ``Output_details`` column B stores an
annual-period timestep, whereas the package time-loop vector contains the 744 h December
initialisation period before the 8760 h annual period.
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.82_best600_v300_output_details_discrepancy_root_cause_layer_capacity_and_node_mapping"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "best600_v300_output_details_root_cause_v082.json"


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def load_best600_v300_output_details_root_cause_metadata_v0_82() -> dict[str, Any]:
    """
    Summary:
        Load the BESTEST600 v3.00 Output_details discrepancy root-cause metadata.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6 and 7.2 verification support
        Annex: None
        Equation/Table: Output_details selected node-temperature diagnostic for BESTEST600 v3.00
        Audit ID: ISO52016_PROC_7_2_BEST600_V300_OUTPUT_DETAILS_ROOT_CAUSE_METADATA_V082
        Normative status: validation-support diagnostic

    Mathematical form:
        metadata = JSON(data/best600_v300_output_details_root_cause_v082.json).

    Parameters:
        None.

    Returns:
        Type: dict[str, object]
        Unit: mixed diagnostic metadata
        Meaning: Root-cause tests, corrected timestep-index rule, corrected comparison metrics, claims, and limitations.

    Assumptions:
        - The workbook cached Output_details values are the reference target for this diagnostic stage.
        - The package 9504-hour vector contains 744 h of initialisation plus 8760 h of annual simulation.
        - Excel VBA is not re-executed.

    Sign convention:
        Temperature differences are package-generated value minus cached Excel value.

    Unit convention:
        Temperatures are °C and differences are K.

    Applicability:
        Applies only to the supplied BESTEST600 v3.00 single-workbook validation route.

    Limitations:
        Does not generalise automatically to every workbook; each workbook must confirm its own initialisation length and Output_details timestep convention.

    Raises:
        OSError: If the metadata file cannot be read.
        json.JSONDecodeError: If the metadata file is malformed.
        ValueError: If the package-version marker is unexpected.

    Examples:
        >>> load_best600_v300_output_details_root_cause_metadata_v0_82()["root_cause_conclusion"]["node_mapping_status"].startswith("Node order")
        True

    Tests:
        Unit tests: tests/test_best600_v300_output_details_root_cause.py.

    Implementation notes:
        This loader is read-only and performs no workbook I/O.
    """
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if data.get("package_version") != PACKAGE_VERSION:
        raise ValueError("Unexpected package_version in v0.82 metadata")
    return data


def build_best600_v300_output_details_timestep_offset_diagnosis_v0_82(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Return the confirmed timestep-offset diagnosis for the BESTEST600 v3.00 Output_details discrepancy.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6 and 7.2 verification support
        Annex: None
        Equation/Table: Output_details column B timestep interpretation
        Audit ID: ISO52016_PROC_7_2_BEST600_V300_OUTPUT_DETAILS_TIMESTEP_OFFSET_DIAGNOSIS_V082
        Normative status: validation-support diagnostic

    Mathematical form:
        zero_based_9504_index = 744 + (Output_details_timestep_1_based - 1).

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional preloaded v0.82 metadata.
            Valid range: Must contain candidate_root_cause_tests when supplied.
            Source: load_best600_v300_output_details_root_cause_metadata_v0_82 or caller.

    Returns:
        Type: dict[str, object]
        Unit: h and dimensionless indices
        Meaning: Confirmed offset rule and selected-period examples.

    Assumptions:
        Output_details column B is an annual-period timestep for the selected periods, not a direct index into the full 9504-hour vector.

    Sign convention:
        Not applicable.

    Unit convention:
        Initialisation offset is in hours.

    Applicability:
        Applies to the v3.00 BESTEST600 workbook route checked in v0.82.

    Limitations:
        The rule must be rechecked for workbooks with a different initialisation period.

    Raises:
        ValueError: If input_data is invalid.

    Examples:
        >>> diag = build_best600_v300_output_details_timestep_offset_diagnosis_v0_82()
        >>> diag["initialization_offset_hours"]
        744

    Tests:
        Unit tests: tests/test_best600_v300_output_details_root_cause.py.

    Implementation notes:
        This function returns stored diagnostic evidence; it does not recalculate the comparison.
    """
    metadata = load_best600_v300_output_details_root_cause_metadata_v0_82() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return dict(_as_mapping(metadata["candidate_root_cause_tests"]["candidate_4_output_details_timestep_index_offset"], "timestep diagnosis"))


def assess_best600_v300_output_details_node_mapping_hypothesis_v0_82(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Return the tested node-mapping hypotheses for the v0.81 Output_details discrepancy.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6 and 7.2 verification support
        Annex: None
        Equation/Table: Output_details columns E:AK node order check
        Audit ID: ISO52016_PROC_7_2_BEST600_V300_OUTPUT_DETAILS_NODE_MAPPING_HYPOTHESIS_V082
        Normative status: validation-support diagnostic

    Mathematical form:
        Compare identity node order and reversed-within-element node order using the v0.81 selected-node rows.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional preloaded v0.82 metadata.
            Valid range: Must contain candidate_root_cause_tests when supplied.
            Source: load_best600_v300_output_details_root_cause_metadata_v0_82 or caller.

    Returns:
        Type: dict[str, object]
        Unit: K
        Meaning: Node-mapping diagnostic metrics and classification.

    Assumptions:
        The simple node-order alternatives tested are sufficient to reject gross E:AK order reversal as the primary cause.

    Sign convention:
        Difference is package minus cached Excel.

    Unit convention:
        Reported errors are K.

    Applicability:
        Applies only to the tested BESTEST600 v3.00 selected node set.

    Limitations:
        Does not test every possible arbitrary permutation, because the corrected timestep comparison already passes with identity node order.

    Raises:
        ValueError: If input_data is invalid.

    Examples:
        >>> assess_best600_v300_output_details_node_mapping_hypothesis_v0_82()["conclusion"]
        'node_mapping_not_primary_root_cause'

    Tests:
        Unit tests: tests/test_best600_v300_output_details_root_cause.py.

    Implementation notes:
        Identity node order is retained after correcting the timestep offset.
    """
    metadata = load_best600_v300_output_details_root_cause_metadata_v0_82() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    tests = _as_mapping(metadata["candidate_root_cause_tests"], "candidate_root_cause_tests")
    return {
        "conclusion": "node_mapping_not_primary_root_cause",
        "identity_order": tests["candidate_1_node_mapping_identity"],
        "reversed_within_each_element": tests["candidate_2_node_mapping_reversed_within_each_element"],
        "final_status": metadata["root_cause_conclusion"]["node_mapping_status"],
    }


def assess_best600_v300_output_details_layer_capacity_hypothesis_v0_82(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Return the layer-capacity root-cause assessment for the BESTEST600 v3.00 Output_details discrepancy.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.7 and 6.5.8 verification support
        Annex: None
        Equation/Table: Node thermal-capacity diagnostic for BESTEST600 v3.00
        Audit ID: ISO52016_PROC_7_2_BEST600_V300_OUTPUT_DETAILS_LAYER_CAPACITY_HYPOTHESIS_V082
        Normative status: validation-support diagnostic

    Mathematical form:
        If corrected timestep comparison passes without changing node capacities, layer capacity is not the primary cause.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional preloaded v0.82 metadata.
            Valid range: Must contain candidate_root_cause_tests when supplied.
            Source: load_best600_v300_output_details_root_cause_metadata_v0_82 or caller.

    Returns:
        Type: dict[str, object]
        Unit: mixed diagnostic flags
        Meaning: Rejected layer-capacity hypothesis and supporting evidence.

    Assumptions:
        The v0.80 package time-loop and v0.82 corrected selected-node comparison use unchanged layer-capacity data.

    Sign convention:
        Not applicable.

    Unit convention:
        Not applicable except for referenced K comparison metrics.

    Applicability:
        Applies to the v3.00 BESTEST600 selected-node discrepancy.

    Limitations:
        Does not prove every layer-capacity detail is generally correct for all cases; it rejects layer capacity as the primary cause of the v0.81 discrepancy.

    Raises:
        ValueError: If input_data is invalid.

    Examples:
        >>> assess_best600_v300_output_details_layer_capacity_hypothesis_v0_82()["classification"]
        'rejected_as_primary_root_cause'

    Tests:
        Unit tests: tests/test_best600_v300_output_details_root_cause.py.

    Implementation notes:
        The corrected comparison is the decisive evidence for this candidate.
    """
    metadata = load_best600_v300_output_details_root_cause_metadata_v0_82() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return dict(_as_mapping(metadata["candidate_root_cause_tests"]["candidate_3_layer_capacity_distribution"], "layer capacity hypothesis"))


def compare_best600_v300_output_details_with_corrected_time_index_v0_82(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Return the corrected BESTEST600 v3.00 Output_details node-temperature comparison.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6 and 7.2 verification support
        Annex: None
        Equation/Table: Corrected Output_details selected-node comparison after 744 h offset
        Audit ID: ISO52016_PROC_7_2_BEST600_V300_OUTPUT_DETAILS_CORRECTED_COMPARISON_V082
        Normative status: validation-support comparison

    Mathematical form:
        delta_node,t = theta_package_node,744+(B_t-1) - theta_cached_Output_details_node,t.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional preloaded v0.82 metadata.
            Valid range: Must contain corrected_output_details_comparison when supplied.
            Source: load_best600_v300_output_details_root_cause_metadata_v0_82 or caller.

    Returns:
        Type: dict[str, object]
        Unit: K
        Meaning: Corrected period and overall comparison statistics and pass/fail flag.

    Assumptions:
        Cached workbook Output_details values are the selected-node reference target.

    Sign convention:
        Difference is package minus cached Excel.

    Unit convention:
        Differences are K.

    Applicability:
        Applies only to the supplied BESTEST600 v3.00 selected periods.

    Limitations:
        Single-case cached-output equivalence; no Excel macro re-execution and no legal certification.

    Raises:
        ValueError: If input_data is invalid.

    Examples:
        >>> compare_best600_v300_output_details_with_corrected_time_index_v0_82()["pass_fail"]["passed"]
        True

    Tests:
        Unit tests: tests/test_best600_v300_output_details_root_cause.py.

    Implementation notes:
        Stored metrics were produced by re-running the package selected-node time loop with corrected indices.
    """
    metadata = load_best600_v300_output_details_root_cause_metadata_v0_82() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return dict(_as_mapping(metadata["corrected_output_details_comparison"], "corrected comparison"))


def summarize_best600_v300_output_details_root_cause_v0_82(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Build the v0.82 BESTEST600 Output_details root-cause summary.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6, 7.1, and 7.2 verification support
        Annex: None
        Equation/Table: BESTEST600 v3.00 Output_details discrepancy diagnostic report
        Audit ID: ISO52016_PROC_7_2_BEST600_V300_OUTPUT_DETAILS_ROOT_CAUSE_SUMMARY_V082
        Normative status: validation-support summary

    Mathematical form:
        summary = selected metadata + root-cause tests + corrected comparison + conservative claims.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional preloaded v0.82 metadata.
            Valid range: Must have the v0.82 schema when supplied.
            Source: load_best600_v300_output_details_root_cause_metadata_v0_82 or caller.

    Returns:
        Type: dict[str, object]
        Unit: mixed report data
        Meaning: Human- and machine-readable summary of the corrected root-cause outcome.

    Assumptions:
        The root-cause metadata was generated from v0.81 discrepancy data and v0.80 time-loop vectors.

    Sign convention:
        Difference values are package minus cached Excel.

    Unit convention:
        K for differences and h for offsets.

    Applicability:
        Applies only to BESTEST600 v3.00 cached workbook route.

    Limitations:
        Does not claim multi-case Clause 7.2 validation.

    Raises:
        ValueError: If input_data is invalid.

    Examples:
        >>> summarize_best600_v300_output_details_root_cause_v0_82()["claims"]["time_index_offset_primary_cause"]
        True

    Tests:
        Unit tests: tests/test_best600_v300_output_details_root_cause.py.

    Implementation notes:
        The full 48 x 33 corrected table is not written into the compact report.
    """
    metadata = load_best600_v300_output_details_root_cause_metadata_v0_82() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return {
        "package_version": metadata["package_version"],
        "audit_id": metadata["audit_id"],
        "workbook_source": metadata["workbook_source"],
        "validation_source_policy": metadata["validation_source_policy"],
        "previous_v081_discrepancy": metadata["previous_v081_discrepancy"],
        "candidate_root_cause_tests": metadata["candidate_root_cause_tests"],
        "corrected_output_details_comparison": metadata["corrected_output_details_comparison"],
        "root_cause_conclusion": metadata["root_cause_conclusion"],
        "claims": metadata["claims"],
        "known_limitations": metadata["known_limitations"],
        "next_step": metadata["next_step"],
    }


def write_best600_v300_output_details_root_cause_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    """
    Summary:
        Write JSON and Markdown reports for the v0.82 BESTEST600 Output_details root-cause diagnostic.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 quality-control reporting and 7.2 verification support
        Annex: None
        Equation/Table: Root-cause report writer for BESTEST600 v3.00 Output_details selected-node discrepancy
        Audit ID: ISO52016_PROC_7_2_WRITE_BEST600_V300_OUTPUT_DETAILS_ROOT_CAUSE_REPORT_V082
        Normative status: validation-support report writer

    Mathematical form:
        Write summary to <file_stem>.json and selected fields to <file_stem>.md.

    Parameters:
        summary:
            Type: dict[str, object]
            Unit: mixed report data
            Meaning: Summary returned by summarize_best600_v300_output_details_root_cause_v0_82.
            Valid range: Must contain corrected_output_details_comparison and root_cause_conclusion.
            Source: caller.
        output_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Target directory for report files.
            Valid range: Writable directory path.
            Source: caller.
        file_stem:
            Type: str
            Unit: filename stem
            Meaning: Basename for JSON and Markdown reports.
            Valid range: Non-empty filename-safe string.
            Source: caller.

    Returns:
        Type: dict[str, str]
        Unit: file paths
        Meaning: JSON and Markdown report paths.

    Assumptions:
        The output directory can be created when missing.

    Sign convention:
        Difference values are package minus cached Excel.

    Unit convention:
        K and h units are written explicitly.

    Applicability:
        Applies to v0.82 report generation only.

    Limitations:
        Report writing does not execute the solver or Excel VBA.

    Raises:
        OSError: If writing fails.
        ValueError: If summary is invalid.

    Examples:
        >>> paths = write_best600_v300_output_details_root_cause_report_files(summarize_best600_v300_output_details_root_cause_v0_82(), 'reports', 'tmp_v082')
        >>> 'markdown' in paths
        True

    Tests:
        Unit tests: tests/test_best600_v300_output_details_root_cause.py.

    Implementation notes:
        The Markdown report emphasizes the corrected timestep-index formula.
    """
    data = dict(_as_mapping(summary, "summary"))
    out = Path(output_dir)
    out.mkdir(parents=True, exist_ok=True)
    json_path = out / f"{file_stem}.json"
    md_path = out / f"{file_stem}.md"
    json_path.write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")
    corrected = _as_mapping(data["corrected_output_details_comparison"], "corrected comparison")
    overall = _as_mapping(corrected["overall"], "corrected overall")
    timestep = _as_mapping(data["candidate_root_cause_tests"]["candidate_4_output_details_timestep_index_offset"], "timestep diagnosis")
    conclusion = _as_mapping(data["root_cause_conclusion"], "root cause conclusion")
    md = [
        "# BESTEST600 v3.00 Output_details root-cause diagnostic — v0.82",
        "",
        f"Package version: `{data['package_version']}`",
        "",
        "## Source",
        "",
        f"- Workbook: `{data['workbook_source']['file_name']}`",
        "- Excel VBA executed in package environment: `False`",
        "- Code.txt used for validation: `False`",
        "",
        "## Root cause",
        "",
        f"- Primary root cause: {conclusion['primary_root_cause']}",
        f"- Corrective action: {conclusion['corrective_action']}",
        f"- Corrected formula: `{timestep['corrected_formula']}`",
        "",
        "## Candidate checks",
        "",
        f"- Node mapping: {conclusion['node_mapping_status']}",
        f"- Layer capacity: {conclusion['layer_capacity_status']}",
        "- Reversed-within-element node order was tested and rejected because it made the error larger.",
        "",
        "## Corrected Output_details comparison",
        "",
        f"- Status: `{corrected['status']}`",
        f"- Hours compared: {overall['hours_compared']}",
        f"- Nodes per hour: {overall['nodes_compared_per_hour']}",
        f"- Values compared: {overall['node_temperature_values_compared']}",
        f"- Max absolute node-temperature difference: {overall['max_absolute_node_temperature_difference_k']:.12g} K",
        f"- Mean absolute node-temperature difference: {overall['mean_absolute_node_temperature_difference_k']:.12g} K",
        f"- Passed: `{corrected['pass_fail']['passed']}` at {corrected['pass_fail']['tolerance_k']} K tolerance",
        "",
        "## Claim gates",
        "",
    ]
    md.extend([f"- {key}: `{value}`" for key, value in data["claims"].items()])
    md.extend(["", "## Limitations", ""])
    md.extend([f"- {item}" for item in data["known_limitations"]])
    md_path.write_text("\n".join(md) + "\n", encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}
