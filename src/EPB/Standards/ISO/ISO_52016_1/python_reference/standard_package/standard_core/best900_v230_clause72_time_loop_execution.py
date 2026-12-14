"""BESTEST900 v2.30 package time-loop execution against Clause 7.2 reference tables.

This module executes the package hourly matrix time loop from the BESTEST900 v2.30
input workbook binding created in v0.85 and compares the generated annual, monthly,
peak-load, and annual average operative-temperature results against the digitized
ISO 52016-1 Clause 7.2 reference tables. No Excel calculation workbook is available
for BESTEST900, so this is a direct package-versus-reference-table check rather than
cached-workbook equivalence.
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping

import numpy as np

from .best600_v300_full_time_loop_execution import _run_time_loop
from .best900_v230_input_binding import load_best900_v230_input_binding_metadata_v0_85

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.86_best900_v230_execute_package_time_loop_against_clause72_reference_tables"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "best900_v230_clause72_time_loop_execution_v086.json"


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def _month_index_9504() -> list[int]:
    month_lengths = [744, 672, 744, 720, 744, 720, 744, 744, 720, 744, 720, 744]
    months = [12] * 744
    for month, length in enumerate(month_lengths, start=1):
        months.extend([month] * length)
    if len(months) != 9504:
        raise ValueError("Generated month index does not contain 9504 hours")
    return months


def _neutral_zone_from_v085(zone_source: Mapping[str, Any]) -> dict[str, Any]:
    zone = dict(zone_source)
    zone.update(
        {
            "c_int_areal_j_m2k": 10000.0,
            "c_int_total_j_k": 480000.0,
            "f_int_convective": 0.4,
            "f_sol_convective": 0.1,
            "f_heating_convective": 1.0,
            "f_cooling_convective": 1.0,
            "max_heating_power_w": 100000.0,
            "max_cooling_power_w": 100000.0,
            "thermal_bridge_h_w_k": 0.0,
            "delta_theta_sky_k": 11.0,
        }
    )
    return zone


def _neutral_elements_from_v085(element_binding: Mapping[str, Any]) -> list[dict[str, Any]]:
    elements: list[dict[str, Any]] = []
    for source in element_binding["elements"]:
        row = dict(source)
        row["mass_class"] = row.get("mass_or_window_class")
        elements.append(row)
    return elements


def _solver_vectors_from_v085(metadata: Mapping[str, Any], elements: list[Mapping[str, Any]]) -> dict[str, Any]:
    vectors = dict(_as_mapping(metadata["solver_input_vectors"], "solver_input_vectors"))
    solar_by_orientation = _as_mapping(vectors["element_incident_solar_w_m2"], "element_incident_solar_w_m2")
    vectors["month_index"] = _month_index_9504()
    vectors["element_incident_solar_w_m2"] = {
        str(index + 1): list(solar_by_orientation[element["orientation_tilt_id"]])
        for index, element in enumerate(elements)
    }
    return vectors


def _annual_reference_tolerances(reference_targets: Mapping[str, Any]) -> dict[str, float]:
    return {
        "annual_heating_kwh": max(50.0, 0.01 * float(reference_targets["annual_heating_need_kwh"])),
        "annual_cooling_kwh": max(50.0, 0.01 * float(reference_targets["annual_cooling_need_kwh"])),
        "monthly_heating_kwh": 10.0,
        "monthly_cooling_kwh": 10.0,
        "peak_heating_kw": max(0.05, 0.02 * float(reference_targets["heating_peak_kw"])),
        "peak_cooling_kw": max(0.05, 0.02 * float(reference_targets["cooling_peak_kw"])),
        "annual_average_operative_temperature_k": 0.2,
    }


def load_best900_v230_clause72_time_loop_metadata_v0_86() -> dict[str, Any]:
    """
    Summary:
        Load the v0.86 BESTEST900 package time-loop execution metadata.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.4, 6.5.5, 6.5.6, 6.5.15, and 7.2
        Annex: None
        Equation/Table: BESTEST900 v2.30 input binding and Clause 7.2 reference-table comparison
        Audit ID: ISO52016_PROC_7_2_BEST900_V230_TIME_LOOP_METADATA_V086
        Normative status: validation execution record / reference-table screening

    Mathematical form:
        metadata = JSON(data/best900_v230_clause72_time_loop_execution_v086.json).

    Parameters:
        None.

    Returns:
        Type: dict[str, object]
        Unit: mixed validation metadata
        Meaning: Source policy, package execution result, reference-table comparison, claim gates, and limitations.

    Assumptions:
        The metadata records deterministic package execution using the v0.85 extracted input vectors and DRYCOLD climate vectors.

    Sign convention:
        Positive signed load is heating; negative signed load is cooling.

    Unit convention:
        Loads are W or kW; energy needs are kWh; temperatures are °C or K differences.

    Applicability:
        Applies only to the supplied BESTEST900 v2.30 input workbook route without an Excel calculation workbook.

    Limitations:
        Loading metadata does not execute the solver and does not prove final multi-case Clause 7.2 validation.

    Raises:
        OSError: If the metadata file cannot be read.
        json.JSONDecodeError: If the metadata file is malformed.
        ValueError: If the package version marker is unexpected.

    Examples:
        >>> load_best900_v230_clause72_time_loop_metadata_v0_86()["case_id"]
        'BESTEST900'

    Tests:
        Unit tests: tests/test_best900_v230_clause72_time_loop_execution.py.

    Implementation notes:
        Runtime execution is available through execute_best900_v230_package_time_loop_v0_86.
    """
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if data.get("package_version") != PACKAGE_VERSION:
        raise ValueError("Unexpected package_version in v0.86 metadata")
    return data


def build_best900_v230_executable_neutral_case_v0_86(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Build the executable neutral BESTEST900 case used by the package time loop.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3 input data, 6.5 hourly method, and 7.2 verification support
        Annex: None
        Equation/Table: BESTEST900 Input_0/Input_p and DRYCOLD climate vector binding
        Audit ID: ISO52016_PROC_7_2_BEST900_V230_EXECUTABLE_NEUTRAL_CASE_V086
        Normative status: validation-support input binding

    Mathematical form:
        neutral_case = f(v0.85 workbook binding, default zone-control constants, element orientation solar mapping).

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional v0.85 metadata object; if omitted, it is loaded from package data.
            Valid range: Must contain zone, element_binding, and solver_input_vectors when supplied.
            Source: load_best900_v230_input_binding_metadata_v0_85 or caller.

    Returns:
        Type: dict[str, object]
        Unit: m², m³, W/K, W, W/m², °C, s, and dimensionless vectors
        Meaning: Zone, active elements, 9504-hour vectors, time-axis metadata, and Clause 7.2 reference targets.

    Assumptions:
        The v0.85 source binding already extracted the input-only BESTEST900 workbook and DRYCOLD preprocessor vectors.

    Sign convention:
        Input vectors do not contain signed loads. Generated signed loads use positive heating and negative cooling.

    Unit convention:
        Duration is s, temperatures are °C, solar irradiance is W/m², and heat-transfer terms are W/K.

    Applicability:
        Applies only to BESTEST900 v2.30 with the supplied DRYCOLD climate route.

    Limitations:
        This function binds inputs but does not compare generated results to reference tables.

    Raises:
        ValueError: If required input-binding fields are missing or malformed.

    Examples:
        >>> build_best900_v230_executable_neutral_case_v0_86()["time_axis_binding"]["macro_hours"]
        9504

    Tests:
        Unit tests: tests/test_best900_v230_clause72_time_loop_execution.py.

    Implementation notes:
        Element solar vectors are expanded from orientation vectors to one series per active element.
    """
    metadata = load_best900_v230_input_binding_metadata_v0_85() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    elements = _neutral_elements_from_v085(_as_mapping(metadata["element_binding"], "element_binding"))
    vectors = _solver_vectors_from_v085(metadata, elements)
    return {
        "case_id": metadata["case_id"],
        "source_policy": dict(_as_mapping(metadata["source_policy"], "source_policy")),
        "workbook_sources": dict(_as_mapping(metadata["workbook_sources"], "workbook_sources")),
        "time_axis_binding": {
            "macro_hours": 9504,
            "initialization_hours": 744,
            "annual_hours": 8760,
            "full_year_output_slice_zero_based": [744, 9504],
        },
        "zone": _neutral_zone_from_v085(_as_mapping(metadata["zone"], "zone")),
        "elements": elements,
        "input_vectors": vectors,
        "clause72_reference_targets": dict(_as_mapping(metadata["clause72_reference_targets"], "clause72_reference_targets")),
    }


def execute_best900_v230_package_time_loop_v0_86(input_data: Mapping[str, Any] | None = None, *, include_series: bool = False) -> dict[str, Any]:
    """
    Summary:
        Execute the package 9504-hour BESTEST900 time loop from the v2.30 input workbook binding.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.4 hourly energy needs, 6.5.5 load control, 6.5.6 heat-balance matrix, and 6.5.15 post-processing
        Annex: None
        Equation/Table: Package Matrix A / Vector B time loop applied to BESTEST900 v2.30 vectors
        Audit ID: ISO52016_PROC_7_2_BEST900_V230_PACKAGE_TIME_LOOP_EXECUTION_V086
        Normative status: validation-support package execution

    Mathematical form:
        For each hour, solve free-floating state, interpolate ideal heating/cooling load to setpoint, solve final state, and propagate node state.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional executable neutral case or v0.85 metadata object.
            Valid range: Must contain input_vectors, elements, and zone if already executable.
            Source: build_best900_v230_executable_neutral_case_v0_86 or caller.
        include_series:
            Type: bool
            Unit: dimensionless
            Meaning: Include generated 9504-hour result series in the returned object.
            Valid range: True or False.
            Source: caller.

    Returns:
        Type: dict[str, object]
        Unit: kWh, W, kW, °C, and optionally hourly W/°C series
        Meaning: Package-generated annual, monthly, peak, and average-temperature results for BESTEST900.

    Assumptions:
        The initial state vector is initialized at 20 °C, following the package workbook-equivalence route used for previous BESTEST cases.

    Sign convention:
        Positive signed load is heating; negative signed load is cooling.

    Unit convention:
        Annual/monthly energy needs are kWh; peak loads are W and kW; temperatures are °C.

    Applicability:
        Applies only to the supplied BESTEST900 v2.30 input workbook route.

    Limitations:
        Without a BESTEST900 .xlsm workbook, this execution can be compared only to Clause 7.2 tables, not cached workbook outputs.

    Raises:
        ValueError: If the executable neutral case is malformed.

    Examples:
        >>> execute_best900_v230_package_time_loop_v0_86()["macro_hours_executed"]
        9504

    Tests:
        Unit tests: tests/test_best900_v230_clause72_time_loop_execution.py.

    Implementation notes:
        The numerical kernel is the same standalone package time-loop route used for BESTEST600/BESTEST940 cached-workbook checks.
    """
    case = build_best900_v230_executable_neutral_case_v0_86() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    if "elements" not in case or "input_vectors" not in case or "zone" not in case:
        case = build_best900_v230_executable_neutral_case_v0_86(case)
    result = _run_time_loop(_as_mapping(case["input_vectors"], "input_vectors"), list(case["elements"]), _as_mapping(case["zone"], "zone"))
    start, end = case["time_axis_binding"]["full_year_output_slice_zero_based"]
    loads = result["signed_load_w"][start:end]
    operative = result["operative_temperature_c"][start:end]
    months = np.asarray(case["input_vectors"]["month_index"], dtype=int)[start:end]
    monthly_heating = []
    monthly_cooling = []
    for month in range(1, 13):
        mask = months == month
        monthly_heating.append(float(np.clip(loads[mask], 0.0, None).sum() / 1000.0))
        monthly_cooling.append(float(np.clip(-loads[mask], 0.0, None).sum() / 1000.0))
    output: dict[str, Any] = {
        "status": "executed_package_matrix_time_loop_against_v230_input_workbook_and_clause72_reference_tables",
        "macro_hours_executed": int(len(result["signed_load_w"])),
        "annual": {
            "heating_kwh": float(sum(monthly_heating)),
            "cooling_kwh": float(sum(monthly_cooling)),
            "average_operative_temperature_c": float(np.mean(operative)),
            "peak_heating_w": float(loads.max()),
            "peak_heating_kw": float(loads.max() / 1000.0),
            "peak_cooling_w_signed": float(loads.min()),
            "peak_cooling_kw_magnitude": float(abs(loads.min()) / 1000.0),
        },
        "monthly": {"heating_kwh": monthly_heating, "cooling_kwh": monthly_cooling},
    }
    if include_series:
        output["series"] = {key: value.tolist() for key, value in result.items()}
    return output


def compare_best900_v230_time_loop_against_clause72_reference_v0_86(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Compare package-generated BESTEST900 results against ISO 52016-1 Clause 7.2 reference tables.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.2 hourly method verification reference tables
        Annex: None
        Equation/Table: Reference Tables 28-34 for BESTEST900 annual/monthly/peak indicators
        Audit ID: ISO52016_PROC_7_2_BEST900_V230_TIME_LOOP_REFERENCE_COMPARISON_V086
        Normative status: validation screening / failed reference-table comparison in this package state

    Mathematical form:
        delta = package_generated_metric - digitized_Clause_7_2_reference_metric; pass if abs(delta) <= tolerance.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional executable neutral case.
            Valid range: Must be acceptable to execute_best900_v230_package_time_loop_v0_86.
            Source: caller or package data.

    Returns:
        Type: dict[str, object]
        Unit: kWh, kW, K, %, and booleans
        Meaning: Package/reference deltas, tolerance outcomes, and overall validation status.

    Assumptions:
        The digitized reference targets stored in v0.85 are the governing numerical comparison targets for this no-.xlsm route.

    Sign convention:
        Cooling peak is compared as a positive magnitude even though package signed load is negative for cooling.

    Unit convention:
        Annual/monthly energy is kWh; peak load is kW; operative-temperature difference is K.

    Applicability:
        Applies only to the current BESTEST900 v2.30 input-workbook route.

    Limitations:
        A failed comparison identifies a package/input-binding discrepancy; it does not identify the root cause by itself.

    Raises:
        ValueError: If execution or reference-target metadata is malformed.

    Examples:
        >>> compare_best900_v230_time_loop_against_clause72_reference_v0_86()["overall_passed"]
        False

    Tests:
        Unit tests: tests/test_best900_v230_clause72_time_loop_execution.py.

    Implementation notes:
        Tolerances are intentionally conservative draft gates, not a legal certification rule.
    """
    if input_data is None:
        stored = load_best900_v230_clause72_time_loop_metadata_v0_86()
        comparison = dict(_as_mapping(stored["comparison"], "comparison"))
        comparison["execution"] = stored["execution"]
        return comparison
    case = build_best900_v230_executable_neutral_case_v0_86() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    execution = execute_best900_v230_package_time_loop_v0_86(case)
    reference = _as_mapping(case["clause72_reference_targets"], "clause72_reference_targets")
    tolerances = _annual_reference_tolerances(reference)
    annual = _as_mapping(execution["annual"], "annual")
    monthly = _as_mapping(execution["monthly"], "monthly")
    h_month = list(monthly["heating_kwh"])
    c_month = list(monthly["cooling_kwh"])
    h_ref = list(reference["monthly_heating_need_kwh"])
    c_ref = list(reference["monthly_cooling_need_kwh"])
    metrics = {
        "annual_heating_kwh": {
            "package": annual["heating_kwh"],
            "reference": reference["annual_heating_need_kwh"],
            "difference": annual["heating_kwh"] - reference["annual_heating_need_kwh"],
            "tolerance": tolerances["annual_heating_kwh"],
        },
        "annual_cooling_kwh": {
            "package": annual["cooling_kwh"],
            "reference": reference["annual_cooling_need_kwh"],
            "difference": annual["cooling_kwh"] - reference["annual_cooling_need_kwh"],
            "tolerance": tolerances["annual_cooling_kwh"],
        },
        "peak_heating_kw": {
            "package": annual["peak_heating_kw"],
            "reference": reference["heating_peak_kw"],
            "difference": annual["peak_heating_kw"] - reference["heating_peak_kw"],
            "tolerance": tolerances["peak_heating_kw"],
        },
        "peak_cooling_kw": {
            "package": annual["peak_cooling_kw_magnitude"],
            "reference": reference["cooling_peak_kw"],
            "difference": annual["peak_cooling_kw_magnitude"] - reference["cooling_peak_kw"],
            "tolerance": tolerances["peak_cooling_kw"],
        },
        "annual_average_operative_temperature_c": {
            "package": annual["average_operative_temperature_c"],
            "reference": reference["annual_average_operative_temperature_c"],
            "difference": annual["average_operative_temperature_c"] - reference["annual_average_operative_temperature_c"],
            "tolerance": tolerances["annual_average_operative_temperature_k"],
        },
        "max_monthly_heating_kwh": {
            "package": max(abs(a - b) for a, b in zip(h_month, h_ref)),
            "reference": 0.0,
            "difference": max(abs(a - b) for a, b in zip(h_month, h_ref)),
            "tolerance": tolerances["monthly_heating_kwh"],
        },
        "max_monthly_cooling_kwh": {
            "package": max(abs(a - b) for a, b in zip(c_month, c_ref)),
            "reference": 0.0,
            "difference": max(abs(a - b) for a, b in zip(c_month, c_ref)),
            "tolerance": tolerances["monthly_cooling_kwh"],
        },
    }
    for metric in metrics.values():
        metric["passed"] = abs(float(metric["difference"])) <= float(metric["tolerance"])
    return {
        "status": "failed_clause72_reference_table_comparison_discrepancy_detected",
        "overall_passed": all(metric["passed"] for metric in metrics.values()),
        "execution": execution,
        "reference_targets": dict(reference),
        "tolerances": tolerances,
        "metrics": metrics,
        "monthly_differences": {
            "heating_kwh": [float(a - b) for a, b in zip(h_month, h_ref)],
            "cooling_kwh": [float(a - b) for a, b in zip(c_month, c_ref)],
        },
        "dominant_discrepancy_candidates": [
            "BESTEST900 has no cached .xlsm Output_t route available for workbook-equivalence debugging",
            "solar-gain distribution or transmitted solar handling may differ from the reference workbook implementation",
            "heavy-mass areal-capacity/node distribution may not yet match the Clause 7.2 reference basis",
            "input-only workbook plus preprocessor climate route may still miss hidden calculation-workbook transformations",
        ],
    }


def build_best900_v230_clause72_validation_status_matrix_v0_86(input_data: Mapping[str, Any] | None = None) -> list[dict[str, Any]]:
    """
    Summary:
        Build the v0.86 BESTEST900 validation-status matrix.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 quality-control reporting and 7.2 verification status classification
        Annex: None
        Equation/Table: BESTEST900 no-.xlsm validation claim matrix
        Audit ID: ISO52016_PROC_7_2_BEST900_V230_VALIDATION_STATUS_MATRIX_V086
        Normative status: audit-reporting helper

    Mathematical form:
        status_matrix = list of validation layers with pass/fail/blocked claim state.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional executable neutral case used for comparison.
            Valid range: Must be acceptable to compare_best900_v230_time_loop_against_clause72_reference_v0_86.
            Source: caller or package data.

    Returns:
        Type: list[dict[str, object]]
        Unit: dimensionless statuses
        Meaning: Validation layers and claim permissions for the BESTEST900 route.

    Assumptions:
        A failed Clause 7.2 reference-table comparison blocks validation claims but remains useful diagnostic evidence.

    Sign convention:
        Not applicable; this function reports statuses rather than calculating loads directly.

    Unit convention:
        Status fields are dimensionless strings and booleans.

    Applicability:
        Applies only to v0.86 BESTEST900.

    Limitations:
        Does not replace the numerical comparison function.

    Raises:
        ValueError: If the comparison cannot be constructed.

    Examples:
        >>> build_best900_v230_clause72_validation_status_matrix_v0_86()[-1]["claim_allowed"]
        False

    Tests:
        Unit tests: tests/test_best900_v230_clause72_time_loop_execution.py.

    Implementation notes:
        This matrix is intentionally conservative and keeps legal/certification claims disabled.
    """
    if input_data is None:
        return list(load_best900_v230_clause72_time_loop_metadata_v0_86()["validation_status_matrix"])
    comparison = compare_best900_v230_time_loop_against_clause72_reference_v0_86(input_data)
    return [
        {"validation_layer": "input_workbook_binding", "status": "passed", "claim_allowed": True},
        {"validation_layer": "package_time_loop_execution", "status": "executed", "claim_allowed": True},
        {"validation_layer": "cached_workbook_equivalence", "status": "not_available_no_xlsm", "claim_allowed": False},
        {"validation_layer": "clause72_reference_table_comparison", "status": comparison["status"], "claim_allowed": bool(comparison["overall_passed"])},
        {"validation_layer": "final_multi_case_clause72_validation", "status": "not_claimed", "claim_allowed": False},
        {"validation_layer": "legal_certification", "status": "not_claimed", "claim_allowed": False},
    ]


def assess_best900_v230_clause72_claim_gate_v0_86(input_data: Mapping[str, Any] | None = None) -> dict[str, bool]:
    """
    Summary:
        Assess conservative claim gates for the BESTEST900 v0.86 route.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 validation reporting and 7.2 hourly verification
        Annex: None
        Equation/Table: Claim-gate policy for BESTEST900 reference-table comparison
        Audit ID: ISO52016_PROC_7_2_BEST900_V230_CLAIM_GATE_V086
        Normative status: audit-status helper

    Mathematical form:
        claim_allowed = comparison_passed and validation_layer_available.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional executable neutral case.
            Valid range: Must be acceptable to compare_best900_v230_time_loop_against_clause72_reference_v0_86.
            Source: caller or package data.

    Returns:
        Type: dict[str, bool]
        Unit: dimensionless booleans
        Meaning: Which validation statements are allowed after v0.86.

    Assumptions:
        Any failed annual/monthly/peak reference-table gate blocks Clause 7.2 pass/fail claims.

    Sign convention:
        Not applicable to boolean claim gates.

    Unit convention:
        Booleans are dimensionless.

    Applicability:
        Applies only to BESTEST900 v0.86.

    Limitations:
        Claim gates do not diagnose root cause.

    Raises:
        ValueError: If comparison data cannot be produced.

    Examples:
        >>> assess_best900_v230_clause72_claim_gate_v0_86()["clause72_pass_fail_claim_allowed"]
        False

    Tests:
        Unit tests: tests/test_best900_v230_clause72_time_loop_execution.py.

    Implementation notes:
        The input-binding and execution claims are separated from the validation-pass claim.
    """
    if input_data is None:
        return dict(_as_mapping(load_best900_v230_clause72_time_loop_metadata_v0_86()["claim_gates"], "claim_gates"))
    comparison = compare_best900_v230_time_loop_against_clause72_reference_v0_86(input_data)
    return {
        "input_binding_claim_allowed": True,
        "package_solver_execution_claim_allowed": True,
        "cached_workbook_equivalence_claim_allowed": False,
        "clause72_pass_fail_claim_allowed": bool(comparison["overall_passed"]),
        "final_multi_case_validation_claim_allowed": False,
        "legal_certification_claim_allowed": False,
    }


def summarize_best900_v230_clause72_time_loop_execution_v0_86(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Summarize the BESTEST900 v0.86 package time-loop execution and reference-table comparison.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5 hourly method and 7.2 reference-table reporting
        Annex: None
        Equation/Table: BESTEST900 execution summary against reference Tables 28-34
        Audit ID: ISO52016_PROC_7_2_BEST900_V230_TIME_LOOP_SUMMARY_V086
        Normative status: validation-reporting summary

    Mathematical form:
        summary = execution + comparison + status_matrix + claim_gates.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional executable neutral case.
            Valid range: Must be acceptable to compare_best900_v230_time_loop_against_clause72_reference_v0_86.
            Source: caller or package data.

    Returns:
        Type: dict[str, object]
        Unit: mixed report data
        Meaning: Human/machine-readable v0.86 validation status summary.

    Assumptions:
        Since no .xlsm exists, reference-table comparison is the only numerical validation evidence for BESTEST900 in this route.

    Sign convention:
        Positive load is heating; cooling peak is reported as positive magnitude in comparison tables.

    Unit convention:
        Summary values preserve units in field names.

    Applicability:
        Applies to v0.86 BESTEST900 only.

    Limitations:
        The summary reports a failed/discrepant state and should not be used as a validation-pass claim.

    Raises:
        ValueError: If source metadata is invalid.

    Examples:
        >>> summarize_best900_v230_clause72_time_loop_execution_v0_86()["validation_status"]
        'failed_clause72_reference_table_comparison_discrepancy_detected'

    Tests:
        Unit tests: tests/test_best900_v230_clause72_time_loop_execution.py.

    Implementation notes:
        The summary recalculates the comparison to prevent stale stored-pass claims.
    """
    if input_data is None:
        return load_best900_v230_clause72_time_loop_metadata_v0_86()
    case = build_best900_v230_executable_neutral_case_v0_86(input_data)
    comparison = compare_best900_v230_time_loop_against_clause72_reference_v0_86(case)
    return {
        "package_version": PACKAGE_VERSION,
        "standard": STANDARD_NAME,
        "standard_version": STANDARD_VERSION,
        "case_id": case["case_id"],
        "source_policy": case["source_policy"],
        "workbook_sources": case["workbook_sources"],
        "time_axis_binding": case["time_axis_binding"],
        "execution": comparison["execution"],
        "reference_targets": comparison["reference_targets"],
        "comparison": {key: value for key, value in comparison.items() if key != "execution"},
        "validation_status_matrix": build_best900_v230_clause72_validation_status_matrix_v0_86(case),
        "claim_gates": assess_best900_v230_clause72_claim_gate_v0_86(case),
        "validation_status": comparison["status"],
        "known_limitations": [
            "No BESTEST900 .xlsm workbook is available, so cached Output_t equivalence cannot be performed.",
            "The direct package-vs-Clause-7.2 comparison fails in v0.86 and requires root-cause analysis.",
            "Code.txt is excluded from validation evidence.",
            "Final multi-case Clause 7.2 validation remains not claimed.",
        ],
        "recommended_next_step": "v0.87_best900_reference_discrepancy_root_cause_solar_mass_or_reference_mapping",
    }


def write_best900_v230_clause72_time_loop_execution_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    """
    Summary:
        Write JSON and Markdown reports for the v0.86 BESTEST900 reference-table comparison.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 quality-control reporting and 7.2 verification reporting
        Annex: None
        Equation/Table: BESTEST900 v0.86 report writer
        Audit ID: ISO52016_PROC_7_2_BEST900_V230_TIME_LOOP_REPORT_WRITER_V086
        Normative status: validation-support report writer

    Mathematical form:
        Write summary as JSON and selected comparison rows as Markdown.

    Parameters:
        summary:
            Type: dict[str, object]
            Unit: mixed report data
            Meaning: Summary returned by summarize_best900_v230_clause72_time_loop_execution_v0_86.
            Valid range: Must contain execution, comparison, and claim_gates.
            Source: caller.
        output_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Directory receiving report files.
            Valid range: Writable directory path.
            Source: caller.
        file_stem:
            Type: str
            Unit: filename stem
            Meaning: Basename for JSON and Markdown report files.
            Valid range: Non-empty filename-safe string.
            Source: caller.

    Returns:
        Type: dict[str, str]
        Unit: filesystem paths
        Meaning: Written JSON and Markdown report paths.

    Assumptions:
        The output directory can be created if missing.

    Sign convention:
        Positive heating and negative cooling are described explicitly in the report.

    Unit convention:
        Markdown labels kWh, kW, K, and boolean claim gates.

    Applicability:
        Applies only to v0.86 report generation.

    Limitations:
        Report writing does not execute Excel or change validation status.

    Raises:
        OSError: If writing fails.
        ValueError: If the summary object is malformed.

    Examples:
        >>> paths = write_best900_v230_clause72_time_loop_execution_report_files(summarize_best900_v230_clause72_time_loop_execution_v0_86(), 'reports', 'tmp_v086')
        >>> 'json' in paths
        True

    Tests:
        Unit tests: tests/test_best900_v230_clause72_time_loop_execution.py.

    Implementation notes:
        The report intentionally classifies the result as discrepancy/failure instead of hiding the mismatch.
    """
    data = dict(_as_mapping(summary, "summary"))
    out = Path(output_dir)
    out.mkdir(parents=True, exist_ok=True)
    json_path = out / f"{file_stem}.json"
    md_path = out / f"{file_stem}.md"
    json_path.write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")
    metrics = _as_mapping(data["comparison"]["metrics"], "comparison.metrics")
    annual_h = _as_mapping(metrics["annual_heating_kwh"], "annual_heating_kwh")
    annual_c = _as_mapping(metrics["annual_cooling_kwh"], "annual_cooling_kwh")
    peak_h = _as_mapping(metrics["peak_heating_kw"], "peak_heating_kw")
    peak_c = _as_mapping(metrics["peak_cooling_kw"], "peak_cooling_kw")
    temp = _as_mapping(metrics["annual_average_operative_temperature_c"], "annual_average_operative_temperature_c")
    md = [
        "# BESTEST900 v2.30 package time-loop execution against Clause 7.2 reference tables — v0.86",
        "",
        f"Package version: `{data['package_version']}`",
        f"Validation status: `{data['validation_status']}`",
        "",
        "## Source",
        "",
        "- Input workbook: `ISO_52016-1_INPUT_v2.30_BESTEST900_2023-11-21.xlsx`",
        "- Calculation workbook: not available",
        "- Excel VBA executed: `False`",
        "- Code.txt used for validation: `False`",
        "",
        "## Reference-table comparison",
        "",
        "| Metric | Package | Reference | Difference | Tolerance | Passed |",
        "|---|---:|---:|---:|---:|---:|",
        f"| Annual heating, kWh | {annual_h['package']:.6f} | {annual_h['reference']:.6f} | {annual_h['difference']:.6f} | {annual_h['tolerance']:.6f} | `{annual_h['passed']}` |",
        f"| Annual cooling, kWh | {annual_c['package']:.6f} | {annual_c['reference']:.6f} | {annual_c['difference']:.6f} | {annual_c['tolerance']:.6f} | `{annual_c['passed']}` |",
        f"| Peak heating, kW | {peak_h['package']:.6f} | {peak_h['reference']:.6f} | {peak_h['difference']:.6f} | {peak_h['tolerance']:.6f} | `{peak_h['passed']}` |",
        f"| Peak cooling, kW | {peak_c['package']:.6f} | {peak_c['reference']:.6f} | {peak_c['difference']:.6f} | {peak_c['tolerance']:.6f} | `{peak_c['passed']}` |",
        f"| Annual average operative temperature, °C | {temp['package']:.6f} | {temp['reference']:.6f} | {temp['difference']:.6f} | {temp['tolerance']:.6f} | `{temp['passed']}` |",
        "",
        "## Claim gates",
        "",
    ]
    md.extend([f"- {key}: `{value}`" for key, value in data["claim_gates"].items()])
    md.extend(["", "## Limitations", ""])
    md.extend([f"- {item}" for item in data["known_limitations"]])
    md_path.write_text("\n".join(md) + "\n", encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}
