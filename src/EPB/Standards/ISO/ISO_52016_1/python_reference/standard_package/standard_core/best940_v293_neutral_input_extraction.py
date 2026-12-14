"""BESTEST940 v2.93 neutral input extraction and cached-output comparison.

This module uses the single workbook ``Demo_ISO_52016-1_v2.93_BEST940_2025-08-12.xlsm``
as validation source. It records the neutral input extraction and validates package
post-processing against cached workbook output tables. It does not execute Excel VBA and does
not yet claim that the full package thermal solver reproduces the workbook.
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping, Sequence

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.74_best940_v293_neutral_input_extraction_and_package_solver_cached_excel_comparison"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "best940_v293_neutral_input_extraction_v074.json"


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def _as_sequence(value: Any, name: str) -> Sequence[Any]:
    if isinstance(value, (str, bytes)) or not isinstance(value, Sequence):
        raise ValueError(f"{name} must be a sequence")
    return value


def _finite_float(value: Any, name: str) -> float:
    if not isinstance(value, (int, float)) or isinstance(value, bool):
        raise ValueError(f"{name} must be a finite numeric value")
    result = float(value)
    if result != result or result in {float("inf"), float("-inf")}:
        raise ValueError(f"{name} must be finite")
    return result


def load_best940_v293_neutral_input_extraction_metadata_v0_74() -> dict[str, Any]:
    """
    Summary:
        Load the v0.74 BESTEST940 neutral input extraction and cached-output comparison metadata.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3, 6.5, 6.5.4.2, 6.5.15, and 7.2
        Annex: None
        Equation/Table: Workbook Method_input/Input_0/Input_p/Input_t/ClimDat_t plus Output_t and Output_m validation tables
        Audit ID: ISO52016_PROC_7_2_BEST940_V293_NEUTRAL_INPUT_EXTRACTION_METADATA_V074
        Normative status: validation support procedure / cached workbook evidence register

    Mathematical form:
        metadata = JSON(data/best940_v293_neutral_input_extraction_v074.json).

    Parameters:
        None.

    Returns:
        Type: dict[str, object]
        Unit: mixed validation metadata
        Meaning: Neutralized workbook inputs, cached output targets, package post-processing comparison, and solver gate status.

    Assumptions:
        - The workbook cached values are already calculated by its VBA macro before upload.
        - Cached workbook values are treated as validation evidence, not as proof of legal compliance.
        - Code.txt is excluded from validation.

    Sign convention:
        Positive signed hourly loads are heating; negative signed hourly loads are cooling.

    Unit convention:
        Hourly loads are W; monthly/annual energy is kWh using W·h/1000 for one-hour intervals.

    Applicability:
        Applies to BESTEST940 in the supplied v2.93 workbook only.

    Limitations:
        - Excel VBA is not executed by this module.
        - The full package thermal solver is not executed against the neutral workbook input in v0.74.
        - Final Clause 7.2 validation and certification are not claimed.

    Raises:
        OSError: If the metadata JSON file is missing or unreadable.
        json.JSONDecodeError: If the metadata JSON file is malformed.

    Examples:
        >>> load_best940_v293_neutral_input_extraction_metadata_v0_74()["workbook_source"]["case_id"]
        'BESTEST940'

    Tests:
        Unit tests: tests/test_best940_v293_neutral_input_extraction.py.

    Implementation notes:
        The function is a read-only metadata loader and does not modify the workbook or execute macros.
    """
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if data.get("package_version") != PACKAGE_VERSION:
        raise ValueError("Unexpected package_version in v0.74 metadata")
    return data


def build_best940_v293_neutral_case_schema_v0_74(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Build the neutral BESTEST940 case schema extracted from the single v2.93 workbook.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3 input data, 6.5 hourly calculation input route, and 7.2 case 940 verification support
        Annex: None
        Equation/Table: Method_input, Input_GrFl, Input_0, Input_p, Input_t, ClimDat_t
        Audit ID: ISO52016_PROC_7_2_BEST940_V293_NEUTRAL_CASE_SCHEMA_V074
        Normative status: validation support procedure / neutral input mapping

    Mathematical form:
        neutral_case = subset(metadata.neutral_input_schema).

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed workbook metadata
            Meaning: Optional already-loaded v0.74 metadata object.
            Valid range: Must contain neutral_input_schema when supplied.
            Source: load_best940_v293_neutral_input_extraction_metadata_v0_74 or caller.

    Returns:
        Type: dict[str, object]
        Unit: mixed input units
        Meaning: Case id, source sheet list, zone constants, element table, operation profile summary, and time axis metadata.

    Assumptions:
        - The extracted values come from the cached workbook, not from a rerun macro.
        - Input cells are interpreted as the workbook already imported BESTEST940 and DRYCOLD input data.

    Sign convention:
        Not applicable to input constants; load sign convention is documented in output comparison functions.

    Unit convention:
        Areas are m²; capacities are J/(m²·K) or J/K; surface coefficients are W/(m²·K); ventilation is recorded in l/(s·m²) and m³/(h·m²).

    Applicability:
        Applies only to the supplied BESTEST940 v2.93 workbook source.

    Limitations:
        - The schema is sufficient for audit traceability and post-processing checks.
        - A complete thermal solver binding remains a subsequent step.

    Raises:
        ValueError: If supplied input_data is not a mapping or lacks neutral_input_schema.

    Examples:
        >>> build_best940_v293_neutral_case_schema_v0_74()["zone"]["useful_floor_area_m2"]
        48.0

    Tests:
        Unit tests: tests/test_best940_v293_neutral_input_extraction.py.

    Implementation notes:
        No national/default choice is inferred silently; values are carried from the workbook metadata.
    """
    metadata = load_best940_v293_neutral_input_extraction_metadata_v0_74() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    schema = dict(_as_mapping(metadata.get("neutral_input_schema"), "neutral_input_schema"))
    return schema


def aggregate_hourly_signed_loads_by_month_v0_74(month_index_series: Sequence[Any], signed_load_w_series: Sequence[Any]) -> dict[str, Any]:
    """
    Summary:
        Aggregate hourly signed sensible loads into monthly heating and cooling energy needs.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.4.2 and 6.5.15 post-processing of hourly output
        Annex: None
        Equation/Table: Output_t to Output_m aggregation route
        Audit ID: ISO52016_PROC_6_5_4_2_BEST940_V293_HOURLY_LOAD_AGGREGATION_V074
        Normative status: validation support helper / explicit W·h aggregation

    Mathematical form:
        Q_H,m = sum(max(Phi_HC,t, 0))/1000; Q_C,m = sum(max(-Phi_HC,t, 0))/1000 for one-hour intervals.

    Parameters:
        month_index_series:
            Type: sequence[int]
            Unit: month index
            Meaning: One month index per hourly load, each in 1..12.
            Valid range: finite sequence with same length as signed_load_w_series.
            Source: Output_t column B or package hourly time axis.
        signed_load_w_series:
            Type: sequence[float]
            Unit: W
            Meaning: Signed hourly sensible heating/cooling load; positive heating, negative cooling.
            Valid range: finite sequence with same length as month_index_series.
            Source: Output_t column AD or package hourly solver output.

    Returns:
        Type: dict[str, object]
        Unit: kWh and counts
        Meaning: Twelve monthly heating/cooling kWh values, annual sums, and hourly counts per month.

    Assumptions:
        - Every supplied load represents a one-hour interval.
        - Cooling need is reported as positive magnitude.

    Sign convention:
        Positive signed load is heating and negative signed load is cooling.

    Unit convention:
        W·h is converted to kWh by division by 1000.

    Applicability:
        Applies to hourly sensible heating/cooling load post-processing.

    Limitations:
        - Does not calculate the load; it only aggregates already-calculated hourly values.
        - Does not handle non-hourly intervals.

    Raises:
        ValueError: If lengths differ, months are outside 1..12, or loads are non-numeric.

    Examples:
        >>> aggregate_hourly_signed_loads_by_month_v0_74([1, 1], [1000.0, -500.0])["monthly_heating_kwh"][0]
        1.0

    Tests:
        Unit tests: tests/test_best940_v293_neutral_input_extraction.py.

    Implementation notes:
        The function is deliberately independent of Excel so it can validate package post-processing.
    """
    months = list(_as_sequence(month_index_series, "month_index_series"))
    loads = list(_as_sequence(signed_load_w_series, "signed_load_w_series"))
    if len(months) != len(loads):
        raise ValueError("month_index_series and signed_load_w_series must have the same length")
    heating = [0.0] * 12
    cooling = [0.0] * 12
    counts = [0] * 12
    for index, (month_value, load_value) in enumerate(zip(months, loads, strict=True)):
        if not isinstance(month_value, int) or isinstance(month_value, bool) or not 1 <= month_value <= 12:
            raise ValueError(f"month_index_series[{index}] must be an integer in 1..12")
        load = _finite_float(load_value, f"signed_load_w_series[{index}]")
        if load > 0.0:
            heating[month_value - 1] += load / 1000.0
        elif load < 0.0:
            cooling[month_value - 1] += -load / 1000.0
        counts[month_value - 1] += 1
    return {
        "monthly_heating_kwh": heating,
        "monthly_cooling_kwh": cooling,
        "annual_heating_kwh": sum(heating),
        "annual_cooling_kwh": sum(cooling),
        "monthly_hour_counts": counts,
    }


def compare_package_postprocessing_to_cached_output_m_v0_74(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Compare package post-processing of cached Output_t loads against cached Output_m monthly and annual results.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.4.2, 6.5.15, and 7.2 case 940 validation support
        Annex: None
        Equation/Table: Output_t hourly loads to Output_m monthly/annual QH/QC
        Audit ID: ISO52016_PROC_7_2_BEST940_V293_PACKAGE_POSTPROCESSING_COMPARISON_V074
        Normative status: validation support comparison / cached workbook evidence

    Mathematical form:
        difference = package_aggregation(Output_t) - cached_Output_m.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional already-loaded v0.74 metadata object.
            Valid range: Must contain package_postprocessing_from_cached_hourly_output_t and cached_excel_outputs when supplied.
            Source: v0.74 metadata.

    Returns:
        Type: dict[str, object]
        Unit: kWh and status strings
        Meaning: Pass/fail status and maximum monthly/annual differences for heating and cooling.

    Assumptions:
        - Cached Output_t values were produced by the workbook macro before upload.
        - Output_m cached values are the workbook monthly aggregation target.

    Sign convention:
        Positive hourly loads are heating; negative hourly loads are cooling.

    Unit convention:
        Differences are reported in kWh.

    Applicability:
        Validates the package load aggregation route, not the full thermal solver.

    Limitations:
        - This comparison does not prove that the package can calculate the same hourly loads from inputs.
        - Excel VBA is not executed.
        - Final Clause 7.2 validation is not claimed.

    Raises:
        ValueError: If supplied input_data is malformed.

    Examples:
        >>> compare_package_postprocessing_to_cached_output_m_v0_74()["status"]
        'passed_cached_hourly_to_monthly_postprocessing_check'

    Tests:
        Unit tests: tests/test_best940_v293_neutral_input_extraction.py.

    Implementation notes:
        The pass status is limited to cached hourly-output post-processing.
    """
    metadata = load_best940_v293_neutral_input_extraction_metadata_v0_74() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    post = dict(_as_mapping(metadata.get("package_postprocessing_from_cached_hourly_output_t"), "package_postprocessing_from_cached_hourly_output_t"))
    comparison = dict(_as_mapping(post.get("comparison_to_output_m"), "comparison_to_output_m"))
    return {
        "audit_id": "ISO52016_PROC_7_2_BEST940_V293_PACKAGE_POSTPROCESSING_COMPARISON_V074",
        "status": comparison.get("status"),
        "monthly_hour_counts": post.get("monthly_hour_counts"),
        "package_monthly_heating_kwh": post.get("monthly_heating_kwh"),
        "package_monthly_cooling_kwh": post.get("monthly_cooling_kwh"),
        "package_annual_heating_kwh": post.get("annual_heating_kwh"),
        "package_annual_cooling_kwh": post.get("annual_cooling_kwh"),
        "max_abs_monthly_heating_difference_kwh": comparison.get("max_abs_monthly_heating_difference_kwh"),
        "max_abs_monthly_cooling_difference_kwh": comparison.get("max_abs_monthly_cooling_difference_kwh"),
        "annual_heating_difference_kwh": comparison.get("annual_heating_difference_kwh"),
        "annual_cooling_difference_kwh": comparison.get("annual_cooling_difference_kwh"),
        "absolute_tolerance_kwh": comparison.get("absolute_tolerance_kwh"),
        "scope": "postprocessing_only_not_full_thermal_solver",
    }


def assess_best940_v293_package_thermal_solver_gate_v0_74(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Assess whether the full package thermal solver is ready for BESTEST940 cached Excel comparison.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5 hourly matrix method and 7.2 verification case 940
        Annex: None
        Equation/Table: Equation (37) time-loop binding to workbook Input_0/Input_t/ClimDat_t
        Audit ID: ISO52016_PROC_7_2_BEST940_V293_THERMAL_SOLVER_GATE_V074
        Normative status: validation release-gate check

    Mathematical form:
        gate = package_solver_outputs_available and neutral_input_bound_to_solver and full_time_loop_executed.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional v0.74 metadata object.
            Valid range: Must contain package_thermal_solver_comparison_to_cached_excel when supplied.
            Source: v0.74 metadata.

    Returns:
        Type: dict[str, object]
        Unit: dimensionless statuses
        Meaning: Solver comparison availability, blockers, and validation claim flags.

    Assumptions:
        - Solver validation requires full neutral input binding, not only cached Output_t aggregation.
        - A 744-hour initialization period must be represented before annual comparison.

    Sign convention:
        Inherited from the hourly load route; positive heating, negative cooling.

    Unit convention:
        Status-only output; no numeric thermal result is calculated here.

    Applicability:
        Applies to the readiness gate before running the package thermal solver against BESTEST940.

    Limitations:
        - Does not execute the thermal solver.
        - Does not produce pass/fail Clause 7.2 validation.

    Raises:
        ValueError: If supplied input_data is malformed.

    Examples:
        >>> assess_best940_v293_package_thermal_solver_gate_v0_74()["package_solver_outputs_available"]
        False

    Tests:
        Unit tests: tests/test_best940_v293_neutral_input_extraction.py.

    Implementation notes:
        This function prevents accidental overclaiming of solver validation.
    """
    metadata = load_best940_v293_neutral_input_extraction_metadata_v0_74() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    gate = dict(_as_mapping(metadata.get("package_thermal_solver_comparison_to_cached_excel"), "package_thermal_solver_comparison_to_cached_excel"))
    return {
        "audit_id": "ISO52016_PROC_7_2_BEST940_V293_THERMAL_SOLVER_GATE_V074",
        "status": gate.get("status"),
        "reason": gate.get("reason"),
        "package_solver_outputs_available": gate.get("package_solver_outputs_available"),
        "python_package_full_thermal_solver_compared_to_excel": gate.get("python_package_full_thermal_solver_compared_to_excel"),
        "postprocessing_compared_to_excel": gate.get("postprocessing_compared_to_excel"),
        "final_clause_7_2_validation_claimed": gate.get("final_clause_7_2_validation_claimed"),
    }


def summarize_best940_v293_neutral_input_extraction_v0_74(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Summarize v0.74 BESTEST940 neutral input extraction and cached-output comparison status.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3, 6.5.4.2, 6.5.15, and 7.2
        Annex: None
        Equation/Table: BESTEST940 v2.93 workbook input and output tables
        Audit ID: ISO52016_PROC_7_2_BEST940_V293_NEUTRAL_INPUT_SUMMARY_V074
        Normative status: validation support summary

    Mathematical form:
        summary = {source, neutral_schema, cached_targets, postprocessing_comparison, solver_gate, claims}.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional v0.74 metadata object.
            Valid range: Must contain the v0.74 metadata structure when supplied.
            Source: v0.74 metadata.

    Returns:
        Type: dict[str, object]
        Unit: mixed metadata and kWh comparison values
        Meaning: Complete v0.74 audit summary.

    Assumptions:
        - Cached workbook outputs are valid source evidence for this limited comparison.
        - Full solver validation remains blocked until the neutral input is bound to the solver.

    Sign convention:
        Positive hourly signed load is heating; negative is cooling.

    Unit convention:
        kWh for monthly/annual load comparisons; W for peak-load references embedded in cached outputs.

    Applicability:
        Applies only to Demo_ISO_52016-1_v2.93_BEST940_2025-08-12.xlsm.

    Limitations:
        - Does not execute Excel macros.
        - Does not execute the full package thermal solver.
        - Does not claim final Clause 7.2 validation or legal certification.

    Raises:
        ValueError: If supplied input_data is malformed.

    Examples:
        >>> summarize_best940_v293_neutral_input_extraction_v0_74()["postprocessing_comparison"]["status"]
        'passed_cached_hourly_to_monthly_postprocessing_check'

    Tests:
        Unit tests: tests/test_best940_v293_neutral_input_extraction.py.

    Implementation notes:
        This summary separates post-processing validation from thermal solver validation.
    """
    metadata = load_best940_v293_neutral_input_extraction_metadata_v0_74() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return {
        "package_version": PACKAGE_VERSION,
        "audit_id": "ISO52016_PROC_7_2_BEST940_V293_NEUTRAL_INPUT_SUMMARY_V074",
        "status": "best940_v293_neutral_input_extracted_postprocessing_compared_solver_blocked",
        "workbook_source": metadata.get("workbook_source"),
        "neutral_case_schema": build_best940_v293_neutral_case_schema_v0_74(metadata),
        "cached_excel_outputs": metadata.get("cached_excel_outputs"),
        "postprocessing_comparison": compare_package_postprocessing_to_cached_output_m_v0_74(metadata),
        "thermal_solver_gate": assess_best940_v293_package_thermal_solver_gate_v0_74(metadata),
        "claims": metadata.get("claims", {}),
        "next_step": metadata.get("next_step"),
    }


def write_best940_v293_neutral_input_extraction_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    """
    Summary:
        Write JSON and Markdown reports for v0.74 BESTEST940 neutral input extraction and cached-output comparison.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 reporting, 7.2 verification support, and package audit reporting
        Annex: None
        Equation/Table: Report over Method_input/Input_0/Input_p/Input_t/ClimDat_t/Output_t/Output_m evidence
        Audit ID: ISO52016_PROC_7_2_WRITE_BEST940_V293_NEUTRAL_INPUT_REPORT_V074
        Normative status: validation support report writer

    Mathematical form:
        files = write(JSON(summary), Markdown(summary)).

    Parameters:
        summary:
            Type: dict[str, object]
            Unit: mixed metadata and kWh comparisons
            Meaning: Summary returned by summarize_best940_v293_neutral_input_extraction_v0_74.
            Valid range: Mapping with workbook_source, neutral_case_schema, postprocessing_comparison, and thermal_solver_gate.
            Source: this module or caller.
        output_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Directory where report files are written.
            Valid range: Writable directory path.
            Source: caller.
        file_stem:
            Type: str
            Unit: file name stem
            Meaning: Stem for JSON and Markdown report files.
            Valid range: Non-empty string compatible with file names.
            Source: caller.

    Returns:
        Type: dict[str, str]
        Unit: path strings
        Meaning: Paths to written JSON and Markdown files.

    Assumptions:
        - The supplied summary has already been validated by its generating functions.

    Sign convention:
        Positive hourly loads are heating and negative loads are cooling, as documented in the report.

    Unit convention:
        Reported numeric values preserve the units stored in summary.

    Applicability:
        Applies to v0.74 audit reporting.

    Limitations:
        - Report writing does not perform additional numerical validation.
        - Final Clause 7.2 validation is not claimed.

    Raises:
        ValueError: If summary or file_stem is invalid.
        OSError: If report files cannot be written.

    Examples:
        >>> s = summarize_best940_v293_neutral_input_extraction_v0_74()
        >>> sorted(write_best940_v293_neutral_input_extraction_report_files(s, 'reports', 'tmp').keys())
        ['json', 'markdown']

    Tests:
        Unit tests: tests/test_best940_v293_neutral_input_extraction.py.

    Implementation notes:
        Markdown is intentionally concise and points readers to the JSON for full element lists.
    """
    if not isinstance(file_stem, str) or not file_stem:
        raise ValueError("file_stem must be a non-empty string")
    summary_map = dict(_as_mapping(summary, "summary"))
    out = Path(output_dir)
    out.mkdir(parents=True, exist_ok=True)
    json_path = out / f"{file_stem}.json"
    md_path = out / f"{file_stem}.md"
    json_path.write_text(json.dumps(summary_map, indent=2, ensure_ascii=False), encoding="utf-8")
    source = _as_mapping(summary_map.get("workbook_source", {}), "summary.workbook_source")
    neutral = _as_mapping(summary_map.get("neutral_case_schema", {}), "summary.neutral_case_schema")
    zone = _as_mapping(neutral.get("zone", {}), "summary.neutral_case_schema.zone")
    elements = list(_as_sequence(neutral.get("elements", []), "summary.neutral_case_schema.elements"))
    post = _as_mapping(summary_map.get("postprocessing_comparison", {}), "summary.postprocessing_comparison")
    gate = _as_mapping(summary_map.get("thermal_solver_gate", {}), "summary.thermal_solver_gate")
    md_lines = [
        "# BESTEST940 v2.93 neutral input extraction and cached-output comparison — v0.74",
        "",
        f"Workbook: `{source.get('file_name')}`",
        f"Case: `{source.get('case_id')}`",
        f"Input workbook copied into calculation workbook: `{source.get('input_file_copied_into_workbook')}`",
        f"Climate workbook copied into calculation workbook: `{source.get('climate_file_copied_into_workbook')}`",
        "",
        "## Neutral input extraction",
        "",
        f"- Useful floor area: {zone.get('useful_floor_area_m2')} m²",
        f"- Air volume: {zone.get('air_volume_m3')} m³",
        f"- Extracted active elements: {len(elements)}",
        f"- Full-year hourly rows: {neutral.get('calculation_period', {}).get('full_year_hours')}",
        "",
        "## Package post-processing comparison from cached Output_t",
        "",
        f"- Status: `{post.get('status')}`",
        f"- Package annual heating from cached Output_t: {post.get('package_annual_heating_kwh')} kWh",
        f"- Package annual cooling from cached Output_t: {post.get('package_annual_cooling_kwh')} kWh",
        f"- Max monthly heating difference vs cached Output_m: {post.get('max_abs_monthly_heating_difference_kwh')} kWh",
        f"- Max monthly cooling difference vs cached Output_m: {post.get('max_abs_monthly_cooling_difference_kwh')} kWh",
        "",
        "## Full thermal solver gate",
        "",
        f"- Status: `{gate.get('status')}`",
        f"- Reason: {gate.get('reason')}",
        "",
        "No Excel VBA macro was executed and no final Clause 7.2 validation/certification is claimed.",
    ]
    md_path.write_text("\n".join(md_lines) + "\n", encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}
