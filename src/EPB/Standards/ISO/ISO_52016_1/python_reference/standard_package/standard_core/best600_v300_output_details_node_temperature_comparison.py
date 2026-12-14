"""BESTEST600 v3.00 Output_details node-temperature extraction and selected-period comparison.

This module uses the cached ``Output_details`` sheet extracted from
``DemoCalc_ISO_52016-1_v3.00_BEST600_DRYCOLD_2026-02-16.xlsm`` and compares the selected
node temperatures for the workbook-selected periods ``m2; d1`` and ``m7; d14`` against
package-generated selected state vectors from the same 9504-hour input basis used in v0.80.
Excel VBA is not executed and ``Code.txt`` remains excluded from validation evidence.
"""

from __future__ import annotations

import inspect
import json
from pathlib import Path
from typing import Any, Mapping

import numpy as np

from . import best600_v300_full_time_loop_execution as v080

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.81_best600_v300_output_details_node_temperature_extraction_and_selected_day_comparison"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "best600_v300_output_details_node_temperature_comparison_v081.json"


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def _run_selected_node_time_loop(selected_steps: list[int] | tuple[int, ...]) -> dict[str, Any]:
    """Internal helper that reuses the v0.80 solver body and records selected state vectors."""
    source = inspect.getsource(v080._run_time_loop)
    source = source.replace(
        "def _run_time_loop(input_vectors: Mapping[str, Any], elements: list[Mapping[str, Any]], zone: Mapping[str, Any]) -> dict[str, np.ndarray]:",
        "def _run_time_loop_selected(input_vectors, elements, zone, selected_steps=None):",
    )
    source = source.replace(
        "solar_gain = np.zeros(n_steps)\n",
        "solar_gain = np.zeros(n_steps)\n    selected_steps = set(selected_steps or [])\n    selected_state = {}\n",
    )
    source = source.replace(
        "loads[step] = load\n    return {",
        "loads[step] = load\n        if step in selected_steps:\n            selected_state[int(step)] = state.copy()\n    return {",
    )
    source = source.replace(
        '"solar_gain_w": solar_gain,\n    }',
        '"solar_gain_w": solar_gain,\n        "selected_state_vector_c": selected_state,\n    }',
    )
    namespace: dict[str, Any] = {"np": np, "_as_mapping": v080._as_mapping, "Mapping": Mapping, "Any": Any}
    exec(source, namespace)
    metadata = v080.load_best600_v300_full_time_loop_execution_metadata_v0_80()
    result = namespace["_run_time_loop_selected"](
        metadata["input_vectors"],
        list(metadata["neutral_case"]["elements"]),
        metadata["neutral_case"]["zone"],
        list(selected_steps),
    )
    return result


def load_best600_v300_output_details_node_temperature_metadata_v0_81() -> dict[str, Any]:
    """
    Summary:
        Load the BESTEST600 v3.00 Output_details node-temperature extraction and selected-period comparison metadata.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.5, 6.5.6, 6.5.15, and 7.2 verification support
        Annex: None
        Equation/Table: Output_details selected 24-hour node-temperature periods from BESTEST600 v3.00 workbook
        Audit ID: ISO52016_PROC_7_2_BEST600_V300_OUTPUT_DETAILS_NODE_TEMP_METADATA_V081
        Normative status: validation support procedure / cached workbook evidence

    Mathematical form:
        metadata = JSON(data/best600_v300_output_details_node_temperature_comparison_v081.json).

    Parameters:
        None.

    Returns:
        Type: dict[str, object]
        Unit: mixed validation metadata
        Meaning: Workbook source, extracted Output_details nodes, generated selected state vectors, comparison metrics, claims, and limitations.

    Assumptions:
        - The selected v3.00 workbook already contains cached calculated Output_details values.
        - The comparison uses the same workbook input vectors as v0.80.
        - Excel VBA is not re-executed.
        - Code.txt is not used.

    Sign convention:
        Node-temperature differences are package-generated value minus cached Excel value.

    Unit convention:
        Node temperatures and differences are stored in °C and K respectively.

    Applicability:
        Applies only to the supplied BESTEST600 v3.00 workbook state.

    Limitations:
        - Single workbook and two selected periods only.
        - The comparison currently detects a discrepancy and is therefore not a final validation pass.
        - Does not claim legal certification.

    Raises:
        OSError: If the metadata file cannot be read.
        json.JSONDecodeError: If the metadata file is malformed.
        ValueError: If the package version marker is unexpected.

    Examples:
        >>> load_best600_v300_output_details_node_temperature_metadata_v0_81()["workbook_source"]["case_id"]
        'BESTEST600'

    Tests:
        Unit tests: tests/test_best600_v300_output_details_node_temperature_comparison.py.

    Implementation notes:
        This loader is read-only and does not open the workbook.
    """
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if data.get("package_version") != PACKAGE_VERSION:
        raise ValueError("Unexpected package_version in v0.81 metadata")
    return data


def extract_best600_v300_output_details_node_temperature_reference_v0_81(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Return the cached Excel Output_details node-temperature reference periods extracted for BESTEST600 v3.00.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6 and 7.2 verification support
        Annex: None
        Equation/Table: Output_details node-temperature rows for workbook-selected periods m2; d1 and m7; d14
        Audit ID: ISO52016_PROC_7_2_BEST600_V300_OUTPUT_DETAILS_REFERENCE_EXTRACTION_V081
        Normative status: validation support reference extraction

    Mathematical form:
        reference = metadata.output_details_reference.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional already-loaded v0.81 metadata object.
            Valid range: Must contain output_details_reference when supplied.
            Source: load_best600_v300_output_details_node_temperature_metadata_v0_81 or caller.

    Returns:
        Type: dict[str, object]
        Unit: °C and time indices
        Meaning: Two 24-hour periods with 33 cached node temperatures per hour.

    Assumptions:
        Output_details contains the cached workbook-calculated node temperatures for the selected periods.

    Sign convention:
        Not applicable for extracted reference temperatures.

    Unit convention:
        Temperatures are °C; differences derived from them are K.

    Applicability:
        Applies only to the supplied BESTEST600 v3.00 workbook state.

    Limitations:
        Does not recalculate the workbook and does not infer missing nodes beyond the extracted E:AK range.

    Raises:
        ValueError: If input_data is invalid.

    Examples:
        >>> ref = extract_best600_v300_output_details_node_temperature_reference_v0_81()
        >>> len(ref["periods"])
        2

    Tests:
        Unit tests: tests/test_best600_v300_output_details_node_temperature_comparison.py.

    Implementation notes:
        The node order follows Output_details columns E:AK and the v0.80 state-vector order.
    """
    metadata = load_best600_v300_output_details_node_temperature_metadata_v0_81() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return dict(_as_mapping(metadata.get("output_details_reference"), "output_details_reference"))


def execute_best600_v300_selected_node_temperature_time_loop_v0_81(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Execute the package time loop and return selected state vectors corresponding to BESTEST600 Output_details rows.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.5 and 6.5.6 hourly matrix solution
        Annex: None
        Equation/Table: Selected package state vectors matching Output_details periods
        Audit ID: ISO52016_PROC_7_2_BEST600_V300_SELECTED_NODE_TIME_LOOP_EXECUTION_V081
        Normative status: validation support execution procedure

    Mathematical form:
        For each selected timestep t, state_vector_t is returned after carrying the package matrix time loop from the initial 20 °C state.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional already-loaded v0.81 metadata object with selected Output_details timesteps.
            Valid range: Must contain output_details_reference when supplied.
            Source: load_best600_v300_output_details_node_temperature_metadata_v0_81 or caller.

    Returns:
        Type: dict[str, object]
        Unit: °C
        Meaning: Generated package node-temperature rows for the selected m2; d1 and m7; d14 periods.

    Assumptions:
        - The v0.80 extracted 9504-hour input vectors are the authoritative package input basis.
        - Initial state vector is 20 °C for all nodes.
        - The selected state-vector order is intended to match Output_details columns E:AK.

    Sign convention:
        Not applicable for returned node temperatures.

    Unit convention:
        Node temperatures are °C.

    Applicability:
        Applies only to BESTEST600 v3.00 selected-period node-temperature comparison.

    Limitations:
        Executes the package time loop, not the Excel VBA macro; v0.81 records a discrepancy against cached Output_details.

    Raises:
        ValueError: If input_data is invalid.
        RuntimeError: If a selected state vector is not produced.

    Examples:
        >>> out = execute_best600_v300_selected_node_temperature_time_loop_v0_81()
        >>> out["selected_periods"][0]["rows"][0]["excel_timestep_1_based"]
        745

    Tests:
        Unit tests: tests/test_best600_v300_output_details_node_temperature_comparison.py.

    Implementation notes:
        The internal solver implementation is reused from v0.80 and instrumented to capture selected state vectors.
    """
    metadata = load_best600_v300_output_details_node_temperature_metadata_v0_81() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    reference = _as_mapping(metadata["output_details_reference"], "output_details_reference")
    selected_steps = [int(row["zero_based_time_index"]) for period in reference["periods"] for row in period["rows"]]
    generated = _run_selected_node_time_loop(selected_steps)["selected_state_vector_c"]
    selected_periods: list[dict[str, Any]] = []
    for period in reference["periods"]:
        rows: list[dict[str, Any]] = []
        for row in period["rows"]:
            idx = int(row["zero_based_time_index"])
            if idx not in generated:
                raise RuntimeError(f"Selected state vector not generated for timestep {idx}")
            rows.append({
                "hour_in_period": int(row["hour_in_period"]),
                "excel_timestep_1_based": int(row["excel_timestep_1_based"]),
                "zero_based_time_index": idx,
                "node_temperatures_c": generated[idx].tolist(),
            })
        selected_periods.append({"period_id": period["period_id"], "rows": rows})
    return {"status": "executed_package_time_loop_selected_state_vectors", "selected_periods": selected_periods}


def compare_best600_v300_output_details_node_temperatures_v0_81(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Compare package-generated selected state vectors to cached Excel Output_details node temperatures.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6 and 7.2 verification support
        Annex: None
        Equation/Table: Output_details selected node-temperature comparison for BESTEST600 v3.00
        Audit ID: ISO52016_PROC_7_2_BEST600_V300_OUTPUT_DETAILS_NODE_TEMP_COMPARISON_V081
        Normative status: validation support comparison procedure

    Mathematical form:
        delta_node,t = theta_package_node,t - theta_cached_Output_details_node,t.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional already-loaded v0.81 metadata object.
            Valid range: Must contain comparison when supplied.
            Source: load_best600_v300_output_details_node_temperature_metadata_v0_81 or caller.

    Returns:
        Type: dict[str, object]
        Unit: K
        Meaning: Period and overall node-temperature difference statistics and pass/fail status.

    Assumptions:
        Cached Output_details values are the comparison target for this validation stage.

    Sign convention:
        Signed difference is package minus cached Excel.

    Unit convention:
        Differences are K; source temperatures are °C.

    Applicability:
        Applies only to the supplied BESTEST600 v3.00 workbook selected periods.

    Limitations:
        The stored comparison detects a failed selected-node equivalence check; this function does not root-cause the discrepancy.

    Raises:
        ValueError: If input_data is invalid.

    Examples:
        >>> compare_best600_v300_output_details_node_temperatures_v0_81()["pass_fail"]["passed"]
        False

    Tests:
        Unit tests: tests/test_best600_v300_output_details_node_temperature_comparison.py.

    Implementation notes:
        Stored comparison metrics were produced by running the package time loop and comparing all 1 584 selected node values.
    """
    metadata = load_best600_v300_output_details_node_temperature_metadata_v0_81() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return dict(_as_mapping(metadata.get("comparison"), "comparison"))


def summarize_best600_v300_output_details_node_temperature_comparison_v0_81(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Build the v0.81 BESTEST600 v3.00 Output_details node-temperature comparison summary.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6, 6.5.15, and 7.2 verification support
        Annex: None
        Equation/Table: BESTEST600 v3.00 Output_details selected-period node-temperature report
        Audit ID: ISO52016_PROC_7_2_BEST600_V300_OUTPUT_DETAILS_NODE_TEMP_SUMMARY_V081
        Normative status: validation support summary

    Mathematical form:
        summary = selected metadata + extraction manifest + comparison + claims.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional already-loaded v0.81 metadata object.
            Valid range: Must have v0.81 schema when supplied.
            Source: load_best600_v300_output_details_node_temperature_metadata_v0_81 or caller.

    Returns:
        Type: dict[str, object]
        Unit: mixed report data
        Meaning: Human/machine-readable summary of source, extraction, comparison, claims, and limitations.

    Assumptions:
        Cached workbook Output_details is the reference target for this stage.

    Sign convention:
        Node-temperature differences are package minus cached Excel.

    Unit convention:
        Temperatures are °C; differences are K.

    Applicability:
        Applies only to the supplied BESTEST600 v3.00 workbook route.

    Limitations:
        Single-case selected-period validation stage only; v0.81 currently reports a discrepancy and no legal certification.

    Raises:
        ValueError: If input_data is invalid.

    Examples:
        >>> summarize_best600_v300_output_details_node_temperature_comparison_v0_81()["claims"]["discrepancy_requires_follow_up"]
        True

    Tests:
        Unit tests: tests/test_best600_v300_output_details_node_temperature_comparison.py.

    Implementation notes:
        The summary omits the full 48 x 33 temperature table to keep reports compact.
    """
    metadata = load_best600_v300_output_details_node_temperature_metadata_v0_81() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return {
        "package_version": metadata["package_version"],
        "audit_id": metadata["audit_id"],
        "workbook_source": metadata["workbook_source"],
        "validation_source_policy": metadata["validation_source_policy"],
        "extraction_manifest": metadata["extraction_manifest"],
        "node_map_count": len(metadata["node_map"]),
        "comparison": metadata["comparison"],
        "claims": metadata["claims"],
        "known_limitations": metadata["known_limitations"],
        "next_step": metadata["next_step"],
    }


def write_best600_v300_output_details_node_temperature_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    """
    Summary:
        Write JSON and Markdown reports for the v0.81 BESTEST600 Output_details node-temperature comparison.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 quality-control reporting and 7.2 verification support
        Annex: None
        Equation/Table: Validation report writer for selected node-temperature comparison
        Audit ID: ISO52016_PROC_7_2_BEST600_V300_OUTPUT_DETAILS_NODE_TEMP_REPORT_WRITER_V081
        Normative status: validation support report writer

    Mathematical form:
        Write summary to <file_stem>.json and selected fields to <file_stem>.md.

    Parameters:
        summary:
            Type: dict[str, object]
            Unit: mixed report data
            Meaning: Summary returned by summarize_best600_v300_output_details_node_temperature_comparison_v0_81.
            Valid range: Must contain comparison and claims.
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
        Meaning: Paths of written JSON and Markdown report files.

    Assumptions:
        The output directory can be created if missing.

    Sign convention:
        Reported signed difference values are package minus cached Excel.

    Unit convention:
        Report lines label K and °C explicitly.

    Applicability:
        Applies to v0.81 report generation only.

    Limitations:
        Report writing does not re-execute the solver and does not root-cause the detected discrepancy.

    Raises:
        OSError: If writing fails.
        ValueError: If summary is invalid.

    Examples:
        >>> paths = write_best600_v300_output_details_node_temperature_report_files(summarize_best600_v300_output_details_node_temperature_comparison_v0_81(), 'reports', 'tmp_v081')
        >>> 'json' in paths
        True

    Tests:
        Unit tests: tests/test_best600_v300_output_details_node_temperature_comparison.py.

    Implementation notes:
        Markdown report text is intentionally compact and does not reproduce workbook formulas.
    """
    data = dict(_as_mapping(summary, "summary"))
    out = Path(output_dir)
    out.mkdir(parents=True, exist_ok=True)
    json_path = out / f"{file_stem}.json"
    md_path = out / f"{file_stem}.md"
    json_path.write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")
    comparison = _as_mapping(data["comparison"], "comparison")
    overall = _as_mapping(comparison["overall"], "comparison.overall")
    claims = _as_mapping(data["claims"], "claims")
    top = comparison.get("top_discrepancies", [])
    md = [
        "# BESTEST600 v3.00 Output_details node-temperature comparison — v0.81",
        "",
        f"Package version: `{data['package_version']}`",
        "",
        "## Source",
        "",
        f"- Workbook: `{data['workbook_source']['file_name']}`",
        "- Excel VBA executed in package environment: `False`",
        "- Code.txt used for validation: `False`",
        "",
        "## Extracted Output_details periods",
        "",
        f"- Source sheet: `{data['extraction_manifest']['source_sheet']}`",
        f"- Hours compared: {overall['hours_compared']}",
        f"- Nodes per hour: {overall['nodes_compared_per_hour']}",
        f"- Node-temperature values compared: {overall['node_temperature_values_compared']}",
        "",
        "## Package selected-node comparison to cached Output_details",
        "",
        f"- Status: `{comparison['status']}`",
        f"- Max absolute node-temperature difference: {overall['max_absolute_node_temperature_difference_k']:.12g} K",
        f"- Mean absolute node-temperature difference: {overall['mean_absolute_node_temperature_difference_k']:.12g} K",
        f"- Mean signed node-temperature difference: {overall['mean_signed_node_temperature_difference_k']:.12g} K",
        f"- Passed: `{comparison['pass_fail']['passed']}`",
        "",
        "## Largest discrepancies",
        "",
    ]
    for item in top[:5]:
        md.append(
            f"- {item['period_id']} hour {item['hour_in_period']}, node {item['node_sequence']} "
            f"({item.get('element_name')}, node {item.get('node_within_element')}): "
            f"{item['package_minus_cached_k']:.6g} K"
        )
    md.extend(["", "## Claims", ""])
    md.extend([f"- {key}: `{value}`" for key, value in claims.items()])
    md.extend(["", "## Limitations", ""])
    md.extend([f"- {item}" for item in data["known_limitations"]])
    md_path.write_text("\n".join(md) + "\n", encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}
