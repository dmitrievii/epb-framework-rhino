"""BESTEST900 v2.30 input-workbook to 9504-hour solver-input binding.

This module replaces the unavailable BESTEST900 calculation workbook route with a
strict input-binding route.  It uses the supplied input-only workbook plus the
available DRYCOLD ISO 52010-1 climate/solar output file to prepare the package
solver input contract, without claiming numerical validation in this step.
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.85_best900_v230_input_workbook_to_9504_hour_solver_input_binding"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "best900_v230_input_workbook_to_9504_hour_solver_input_binding_v085.json"


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def load_best900_v230_input_binding_metadata_v0_85() -> dict[str, Any]:
    """
    Summary:
        Load the v0.85 BESTEST900 v2.30 input-to-solver binding metadata.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3 input data, 6.5 hourly method input route, and 7.2 verification support
        Annex: None
        Equation/Table: BESTEST900 v2.30 input workbook and DRYCOLD 9504-hour climate vector binding
        Audit ID: ISO52016_PROC_7_2_BEST900_V230_INPUT_BINDING_METADATA_V085
        Normative status: validation support metadata / not numerical pass-fail validation

    Parameters:
        None.

    Returns:
        Type: dict[str, object]
        Unit: mixed metadata
        Meaning: Workbook source control, 9504-hour vector summaries, element binding, reference targets, status matrix, and claim gates.

    Assumptions:
        - The BESTEST900 .xlsx file is input-only and contains no cached Output_t, Output_m, or Output_details.
        - DRYCOLD climate/solar vectors are taken from the supplied ISO 52010-1 preprocessor output workbook.
        - ISO 52016-1 remains the hourly zone solver and other standards packages remain preprocessors.
        - Code.txt is not used as validation evidence.

    Sign convention:
        This metadata contains no package-generated signed load results. Future signed loads should use positive heating and negative cooling.

    Unit convention:
        Temperatures are °C, heat-transfer coefficients are W/K, gains are W or W/m², areas are m², and time durations are s.

    Applicability:
        Applies only to the supplied BESTEST900 v2.30 input workbook and DRYCOLD climate route captured in v0.85.

    Limitations:
        The function does not execute the package thermal solver, does not execute Excel VBA, and does not claim Clause 7.2 pass/fail validation.

    Raises:
        OSError: If the package data file cannot be read.
        json.JSONDecodeError: If the package data file is malformed.
        ValueError: If the package version marker is unexpected.

    Examples:
        >>> load_best900_v230_input_binding_metadata_v0_85()["case_id"]
        'BESTEST900'

    Tests:
        Unit tests: tests/test_best900_v230_input_binding.py.

    Implementation notes:
        The package stores extracted vectors and metadata as JSON to keep tests deterministic and independent of user-uploaded workbooks.
    """
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if data.get("package_version") != PACKAGE_VERSION:
        raise ValueError("Unexpected package_version in v0.85 metadata")
    return data


def extract_best900_v230_9504_hour_profile_vectors_v0_85(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Return the 9504-hour profile-vector binding extracted from BESTEST900 Input_p.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3 input data and 6.5 hourly method profiles
        Annex: None
        Equation/Table: Input_p rows 17-9520 and solver input-vector preparation
        Audit ID: ISO52016_PROC_7_2_BEST900_V230_PROFILE_VECTOR_BINDING_V085
        Normative status: validation support input extraction

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional already-loaded v0.85 metadata object.
            Valid range: Must contain solver_input_vectors and profile_vector_stats when supplied.
            Source: load_best900_v230_input_binding_metadata_v0_85 or caller.

    Returns:
        Type: dict[str, object]
        Unit: °C, W, W/K, s, and dimensionless row counts
        Meaning: Solver-facing duration, heating/cooling setpoint, ventilation, internal-gain, and profile-statistic vectors.

    Assumptions:
        Input_p row 17 is timestep 1 of the 9504-hour run and row 761 is the first annual-period hour after 744 initialization hours.

    Sign convention:
        Internal heat gains are positive heat inputs. Heating/cooling setpoints are scalar temperature targets, not signed loads.

    Unit convention:
        Duration is s, setpoints are °C, ventilation heat transfer is W/K, and internal heat gain is W.

    Applicability:
        Applies only to BESTEST900 v2.30 Input_p as captured in v0.85.

    Limitations:
        The extracted profile vectors alone are not sufficient for numerical validation without climate, element data, and solver execution.

    Raises:
        ValueError: If input_data is invalid or required vector fields are missing.

    Examples:
        >>> len(extract_best900_v230_9504_hour_profile_vectors_v0_85()["heating_setpoint_c"])
        9504

    Tests:
        Unit tests: tests/test_best900_v230_input_binding.py.

    Implementation notes:
        The returned object intentionally includes only solver-facing derived vectors, not every raw Input_p column.
    """
    metadata = load_best900_v230_input_binding_metadata_v0_85() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    vectors = dict(_as_mapping(metadata.get("solver_input_vectors"), "solver_input_vectors"))
    return {
        "duration_s": list(vectors["duration_s"]),
        "heating_setpoint_c": list(vectors["heating_setpoint_c"]),
        "cooling_setpoint_c": list(vectors["cooling_setpoint_c"]),
        "ventilation_heat_transfer_w_k": list(vectors["ventilation_heat_transfer_w_k"]),
        "internal_heat_gain_w": list(vectors["internal_heat_gain_w"]),
        "profile_vector_stats": dict(_as_mapping(metadata.get("profile_vector_stats"), "profile_vector_stats")),
        "time_axis_binding": dict(_as_mapping(metadata.get("time_axis_binding"), "time_axis_binding")),
    }


def extract_best900_v230_element_table_binding_v0_85(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Return the BESTEST900 active element table mapped from Input_0 into package solver fields.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.7 node properties and 6.5.8 thermal transmission properties
        Annex: None
        Equation/Table: Input_0 element table rows 29-44
        Audit ID: ISO52016_PROC_7_2_BEST900_V230_ELEMENT_BINDING_V085
        Normative status: validation support input extraction

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional already-loaded v0.85 metadata object.
            Valid range: Must contain element_binding when supplied.
            Source: load_best900_v230_input_binding_metadata_v0_85 or caller.

    Returns:
        Type: dict[str, object]
        Unit: m², W/(m²·K), m²K/W, J/(m²·K), and dimensionless coefficients
        Meaning: Active element count, element records, and required/available solar orientation identifiers.

    Assumptions:
        Elements with area equal to zero or subtype NA are inactive dummy elements and are excluded from the active solver set.

    Sign convention:
        Element areas and transfer coefficients are positive. Solar absorptance and g-values are dimensionless non-negative factors.

    Unit convention:
        Areas are m², heat-transfer coefficients are W/(m²·K), thermal resistance is m²K/W, and areal capacity is J/(m²·K).

    Applicability:
        Applies to BESTEST900 v2.30 Input_0 as captured in v0.85.

    Limitations:
        The function does not perform layer-by-layer property recalculation; it returns workbook-level equivalent element values.

    Raises:
        ValueError: If input_data is invalid or element_binding is missing.

    Examples:
        >>> extract_best900_v230_element_table_binding_v0_85()["active_element_count"]
        7

    Tests:
        Unit tests: tests/test_best900_v230_input_binding.py.

    Implementation notes:
        This binding is intentionally separate from the future preprocessor route for ISO 6946, ISO 13786, ISO 10077, and ISO 52022 data.
    """
    metadata = load_best900_v230_input_binding_metadata_v0_85() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return dict(_as_mapping(metadata.get("element_binding"), "element_binding"))


def extract_best900_drycold_climate_binding_v0_85(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Return the DRYCOLD 9504-hour climate and solar binding used for BESTEST900.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5 hourly boundary conditions and 7.2 BESTEST weather support
        Annex: None
        Equation/Table: Climatic data vectors from ISO 52010-1 DRYCOLD output workbook
        Audit ID: ISO52016_PROC_7_2_BEST900_DRYCOLD_CLIMATE_BINDING_V085
        Normative status: validation support input extraction / external preprocessor output

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional already-loaded v0.85 metadata object.
            Valid range: Must contain solver_input_vectors and climate_vector_stats when supplied.
            Source: load_best900_v230_input_binding_metadata_v0_85 or caller.

    Returns:
        Type: dict[str, object]
        Unit: °C and W/m²
        Meaning: External-air temperature, supply-temperature proxy, element incident solar vectors, and climate-vector statistics.

    Assumptions:
        Supply air temperature is bound to external air temperature for this BESTEST input-binding route until a ventilation preprocessor overrides it.

    Sign convention:
        Solar irradiance values are non-negative incident fluxes. External temperatures follow the workbook sign convention in °C.

    Unit convention:
        Temperature is °C and irradiance is W/m².

    Applicability:
        Applies to the supplied DRYCOLD 9504-hour ISO 52010-1 output workbook used by the BESTEST cases.

    Limitations:
        The function does not recalculate solar irradiance. It treats the ISO 52010-1 workbook output as a preprocessor result.

    Raises:
        ValueError: If input_data is invalid or required climate vectors are missing.

    Examples:
        >>> len(extract_best900_drycold_climate_binding_v0_85()["external_air_temperature_c"])
        9504

    Tests:
        Unit tests: tests/test_best900_v230_input_binding.py.

    Implementation notes:
        This function implements the chosen modular architecture: ISO 52010-1 supplies climate/solar inputs, ISO 52016-1 remains the zone solver.
    """
    metadata = load_best900_v230_input_binding_metadata_v0_85() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    vectors = _as_mapping(metadata.get("solver_input_vectors"), "solver_input_vectors")
    return {
        "external_air_temperature_c": list(vectors["external_air_temperature_c"]),
        "supply_temperature_c": list(vectors["supply_temperature_c"]),
        "element_incident_solar_w_m2": dict(_as_mapping(vectors["element_incident_solar_w_m2"], "element_incident_solar_w_m2")),
        "climate_vector_stats": dict(_as_mapping(metadata.get("climate_vector_stats"), "climate_vector_stats")),
        "climate_source": dict(_as_mapping(_as_mapping(metadata.get("workbook_sources"), "workbook_sources").get("climate_workbook"), "climate_workbook")),
    }


def build_best900_v230_9504_hour_solver_input_binding_v0_85(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Build the complete BESTEST900 v2.30 package solver-input contract for a future 9504-hour run.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.4, 6.5.5, 6.5.6, 6.5.7, 6.5.8, and 7.2
        Annex: None
        Equation/Table: Input_p, Input_0, Method_input, and DRYCOLD climate vector binding to the hourly solver interface
        Audit ID: ISO52016_PROC_7_2_BEST900_V230_9504_SOLVER_INPUT_BINDING_V085
        Normative status: validation support input binding / not solver result

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional already-loaded v0.85 metadata object.
            Valid range: Must contain zone, element_binding, solver_input_vectors, and time_axis_binding when supplied.
            Source: load_best900_v230_input_binding_metadata_v0_85 or caller.

    Returns:
        Type: dict[str, object]
        Unit: mixed solver contract
        Meaning: Zone scalar data, active elements, time-axis metadata, and all 9504-hour vectors needed by the package hourly solver.

    Assumptions:
        The future solver run will use the first 744 hours as cyclic initialization and report the following 8760 hours as the annual period.

    Sign convention:
        The binding contains no signed load result. Future loads should be positive for heating and negative for cooling.

    Unit convention:
        SI units are used: s, °C, W, W/K, m², W/(m²·K), m²K/W, and J/(m²·K).

    Applicability:
        Applies only to the BESTEST900 v2.30 input workbook plus DRYCOLD climate source captured in v0.85.

    Limitations:
        The function does not solve the hourly matrix and does not compare generated results to Clause 7.2 reference tables.

    Raises:
        ValueError: If input_data is invalid or required sections are missing.

    Examples:
        >>> build_best900_v230_9504_hour_solver_input_binding_v0_85()["time_axis_binding"]["profile_rows"]
        9504

    Tests:
        Unit tests: tests/test_best900_v230_input_binding.py.

    Implementation notes:
        The returned contract is intentionally explicit so v0.86 can run the package time loop without re-opening the spreadsheet.
    """
    metadata = load_best900_v230_input_binding_metadata_v0_85() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return {
        "case_id": metadata["case_id"],
        "zone": dict(_as_mapping(metadata.get("zone"), "zone")),
        "time_axis_binding": dict(_as_mapping(metadata.get("time_axis_binding"), "time_axis_binding")),
        "elements": list(_as_mapping(metadata.get("element_binding"), "element_binding")["elements"]),
        "solver_input_vectors": dict(_as_mapping(metadata.get("solver_input_vectors"), "solver_input_vectors")),
        "clause72_reference_targets": dict(_as_mapping(metadata.get("clause72_reference_targets"), "clause72_reference_targets")),
    }


def assess_best900_v230_9504_hour_binding_completeness_v0_85(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Assess whether the BESTEST900 v2.30 input binding is complete enough for a future solver run.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5 hourly method input completeness and 7.2 validation readiness
        Annex: None
        Equation/Table: 9504-hour input-vector completeness gate
        Audit ID: ISO52016_PROC_7_2_BEST900_V230_BINDING_COMPLETENESS_V085
        Normative status: validation support gate / not numerical validation

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional already-loaded v0.85 metadata object.
            Valid range: Must contain binding_completeness and solver_input_vectors when supplied.
            Source: load_best900_v230_input_binding_metadata_v0_85 or caller.

    Returns:
        Type: dict[str, object]
        Unit: dimensionless status flags and counts
        Meaning: Completeness flags, vector length checks, missing output-source status, and readiness for v0.86 solver execution.

    Assumptions:
        All solver-facing vector lengths must be exactly 9504 before package time-loop execution is allowed.

    Sign convention:
        Not applicable.

    Unit convention:
        Counts and Booleans are dimensionless.

    Applicability:
        Applies only to the v0.85 BESTEST900 binding route.

    Limitations:
        Completeness does not imply numerical correctness or pass/fail validation.

    Raises:
        ValueError: If input_data is invalid or required sections are missing.

    Examples:
        >>> assess_best900_v230_9504_hour_binding_completeness_v0_85()["ready_for_package_solver_execution_against_clause72_reference_tables"]
        True

    Tests:
        Unit tests: tests/test_best900_v230_input_binding.py.

    Implementation notes:
        This gate deliberately keeps cached workbook equivalence false because no BESTEST900 .xlsm was provided.
    """
    metadata = load_best900_v230_input_binding_metadata_v0_85() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    vectors = _as_mapping(metadata.get("solver_input_vectors"), "solver_input_vectors")
    lengths: dict[str, int] = {}
    for key, value in vectors.items():
        if key == "element_incident_solar_w_m2":
            for skey, svalue in _as_mapping(value, key).items():
                lengths[f"{key}.{skey}"] = len(svalue)  # type: ignore[arg-type]
        else:
            lengths[key] = len(value)  # type: ignore[arg-type]
    complete = dict(_as_mapping(metadata.get("binding_completeness"), "binding_completeness"))
    complete["vector_lengths"] = lengths
    complete["all_vector_lengths_equal_9504_recomputed"] = all(length == 9504 for length in lengths.values())
    return complete


def build_best900_v230_binding_status_matrix_v0_85(input_data: Mapping[str, Any] | None = None) -> list[dict[str, Any]]:
    """
    Summary:
        Build the v0.85 BESTEST900 binding validation-status matrix.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 report status and 7.2 validation readiness
        Annex: None
        Equation/Table: BESTEST900 binding status matrix
        Audit ID: ISO52016_PROC_7_2_BEST900_V230_BINDING_STATUS_MATRIX_V085
        Normative status: validation support report / claim-gate matrix

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional already-loaded v0.85 metadata object.
            Valid range: Must contain validation_status_matrix when supplied.
            Source: load_best900_v230_input_binding_metadata_v0_85 or caller.

    Returns:
        Type: list[dict[str, object]]
        Unit: dimensionless status rows
        Meaning: Status rows separating input binding, climate binding, solver execution, cached equivalence, and final claims.

    Assumptions:
        Claim gates must be conservative: input binding can pass while numerical validation remains unclaimed.

    Sign convention:
        Not applicable.

    Unit convention:
        Labels and Booleans are dimensionless.

    Applicability:
        Applies to v0.85 BESTEST900 binding status reporting.

    Limitations:
        The status matrix is not a substitute for v0.86 solver execution and reference-table comparison.

    Raises:
        ValueError: If input_data is invalid or validation_status_matrix is missing.

    Examples:
        >>> any(row["validation_layer"] == "package_solver_execution" for row in build_best900_v230_binding_status_matrix_v0_85())
        True

    Tests:
        Unit tests: tests/test_best900_v230_input_binding.py.

    Implementation notes:
        Each row has a claim_allowed field so reports cannot accidentally overstate validation status.
    """
    metadata = load_best900_v230_input_binding_metadata_v0_85() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    rows = metadata.get("validation_status_matrix")
    if not isinstance(rows, list):
        raise ValueError("validation_status_matrix must be a list")
    return [dict(_as_mapping(row, "validation_status_matrix row")) for row in rows]


def assess_best900_v230_binding_claim_gate_v0_85(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Return conservative claim gates for the BESTEST900 v2.30 input-binding route.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 and 7.2 validation reporting control
        Annex: None
        Equation/Table: BESTEST900 v0.85 claim-gate policy
        Audit ID: ISO52016_PROC_7_2_BEST900_V230_BINDING_CLAIM_GATE_V085
        Normative status: validation support claim-control procedure

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional already-loaded v0.85 metadata object.
            Valid range: Must contain claim_gates when supplied.
            Source: load_best900_v230_input_binding_metadata_v0_85 or caller.

    Returns:
        Type: dict[str, object]
        Unit: dimensionless Booleans and labels
        Meaning: Allowed and disallowed claims after the v0.85 input-binding step.

    Assumptions:
        Numerical validation claims require package-generated results and an approved reference/tolerance comparison.

    Sign convention:
        Not applicable.

    Unit convention:
        Booleans are dimensionless.

    Applicability:
        Applies only to v0.85 BESTEST900 input binding.

    Limitations:
        Claim gates do not evaluate numerical results because no time-loop execution is performed in v0.85.

    Raises:
        ValueError: If input_data is invalid or claim_gates is missing.

    Examples:
        >>> assess_best900_v230_binding_claim_gate_v0_85()["input_binding_claim_allowed"]
        True

    Tests:
        Unit tests: tests/test_best900_v230_input_binding.py.

    Implementation notes:
        The gate keeps final Clause 7.2 and legal/certification claims false.
    """
    metadata = load_best900_v230_input_binding_metadata_v0_85() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return dict(_as_mapping(metadata.get("claim_gates"), "claim_gates"))


def summarize_best900_v230_input_binding_v0_85(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Build a compact report summary for the BESTEST900 v2.30 input-to-solver binding.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 report content and 7.2 validation readiness
        Annex: None
        Equation/Table: BESTEST900 v0.85 binding summary
        Audit ID: ISO52016_PROC_7_2_BEST900_V230_BINDING_SUMMARY_V085
        Normative status: validation support summary / not final validation

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional already-loaded v0.85 metadata object.
            Valid range: Must contain all v0.85 metadata sections when supplied.
            Source: load_best900_v230_input_binding_metadata_v0_85 or caller.

    Returns:
        Type: dict[str, object]
        Unit: mixed summary values
        Meaning: Main input source, time-axis binding, active elements, claim gates, reference targets, and validation status.

    Assumptions:
        v0.85 is a preparatory binding step before numerical BESTEST900 execution.

    Sign convention:
        Future loads should use positive heating and negative cooling, but no load results are reported here.

    Unit convention:
        Summary values retain their source units: hours, m², m³, W/K, W/m², kWh, kW, and °C.

    Applicability:
        Applies only to the v0.85 BESTEST900 input-binding package state.

    Limitations:
        The summary cannot be interpreted as a BESTEST900 pass/fail result.

    Raises:
        ValueError: If input_data is invalid.

    Examples:
        >>> summarize_best900_v230_input_binding_v0_85()["validation_status"]
        'passed_input_to_9504_hour_solver_input_binding_no_numeric_validation_claim'

    Tests:
        Unit tests: tests/test_best900_v230_input_binding.py.

    Implementation notes:
        The summary is used by main.py and final audit reporting.
    """
    metadata = load_best900_v230_input_binding_metadata_v0_85() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    completeness = assess_best900_v230_9504_hour_binding_completeness_v0_85(metadata)
    zone = _as_mapping(metadata.get("zone"), "zone")
    element_binding = _as_mapping(metadata.get("element_binding"), "element_binding")
    return {
        "package_version": PACKAGE_VERSION,
        "case_id": metadata["case_id"],
        "validation_status": metadata["validation_status"],
        "input_workbook": _as_mapping(_as_mapping(metadata.get("workbook_sources"), "workbook_sources").get("input_workbook"), "input_workbook"),
        "climate_workbook": _as_mapping(_as_mapping(metadata.get("workbook_sources"), "workbook_sources").get("climate_workbook"), "climate_workbook"),
        "time_axis_binding": _as_mapping(metadata.get("time_axis_binding"), "time_axis_binding"),
        "zone": dict(zone),
        "active_element_count": element_binding.get("active_element_count"),
        "orientation_keys_required": element_binding.get("orientation_keys_required"),
        "orientation_keys_available": element_binding.get("orientation_keys_available"),
        "binding_completeness": completeness,
        "claim_gates": assess_best900_v230_binding_claim_gate_v0_85(metadata),
        "reference_targets": _as_mapping(metadata.get("clause72_reference_targets"), "clause72_reference_targets"),
        "status_matrix": build_best900_v230_binding_status_matrix_v0_85(metadata),
        "recommended_next_step": metadata.get("recommended_next_step"),
    }


def write_best900_v230_input_binding_report_files(summary: Mapping[str, Any] | None = None, output_root: str | Path = ".", stem: str = "best900_v230_input_binding_v0_85") -> dict[str, str]:
    """
    Summary:
        Write JSON and Markdown reports for the BESTEST900 v2.30 input-binding step.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 calculation report and 7.2 validation evidence reporting
        Annex: None
        Equation/Table: BESTEST900 v0.85 report writer
        Audit ID: ISO52016_PROC_7_2_WRITE_BEST900_V230_BINDING_REPORT_V085
        Normative status: validation support report writer

    Parameters:
        summary:
            Type: dict[str, object] | None
            Unit: mixed summary values
            Meaning: Optional summary from summarize_best900_v230_input_binding_v0_85.
            Valid range: Must contain package_version, case_id, status_matrix, and claim_gates when supplied.
            Source: summarize_best900_v230_input_binding_v0_85 or caller.
        output_root:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Package root or report directory. If a package root is supplied, files are written under reports/.
            Valid range: Existing or creatable path.
            Source: Caller.
        stem:
            Type: str
            Unit: filename stem
            Meaning: Base filename for report files.
            Valid range: Non-empty filename-safe string.
            Source: Caller.

    Returns:
        Type: dict[str, str]
        Unit: file paths
        Meaning: Paths of the written JSON and Markdown report files.

    Assumptions:
        Report writing is deterministic and does not recalculate workbook values.

    Sign convention:
        Not applicable.

    Unit convention:
        Report values retain the units documented in the summary.

    Applicability:
        Applies only to v0.85 BESTEST900 input-binding report generation.

    Limitations:
        The report states input-binding readiness only and does not claim numerical validation.

    Raises:
        OSError: If the output directory or files cannot be written.
        ValueError: If summary is invalid.

    Examples:
        >>> paths = write_best900_v230_input_binding_report_files()
        >>> sorted(paths)
        ['json', 'markdown']

    Tests:
        Unit tests: tests/test_best900_v230_input_binding.py.

    Implementation notes:
        If output_root is the package root, reports are written to output_root/reports for consistency with previous versions.
    """
    data = summarize_best900_v230_input_binding_v0_85() if summary is None else dict(_as_mapping(summary, "summary"))
    root = Path(output_root)
    reports = root / "reports" if root.name != "reports" else root
    reports.mkdir(parents=True, exist_ok=True)
    json_path = reports / f"{stem}.json"
    md_path = reports / f"{stem}.md"
    json_path.write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")
    gates = _as_mapping(data.get("claim_gates"), "claim_gates")
    time_axis = _as_mapping(data.get("time_axis_binding"), "time_axis_binding")
    zone = _as_mapping(data.get("zone"), "zone")
    lines = [
        f"# BESTEST900 v2.30 input-workbook to 9504-hour solver-input binding — {PACKAGE_VERSION}",
        "",
        f"Case: `{data['case_id']}`",
        f"Status: `{data['validation_status']}`",
        "",
        "## Source policy",
        "",
        "ISO 52016-1 remains the hourly zone solver. Other validated standards packages are treated as preprocessors. Code.txt is not used for validation.",
        "",
        "## Extracted binding",
        "",
        f"- Profile rows: {time_axis['profile_rows']}",
        f"- Climate rows: {time_axis['climate_rows']}",
        f"- Initialization hours: {time_axis['initialization_hours']}",
        f"- Annual output hours: {time_axis['annual_output_hours']}",
        f"- Useful floor area: {zone['useful_floor_area_m2']} m²",
        f"- Air volume: {zone['air_volume_m3']} m³",
        f"- Active elements: {data['active_element_count']}",
        f"- Required solar orientation keys: {', '.join(data['orientation_keys_required'])}",
        "",
        "## Claim gates",
        "",
    ]
    for key, value in gates.items():
        lines.append(f"- `{key}`: `{value}`")
    lines.extend([
        "",
        "## Interpretation",
        "",
        "The input binding is complete enough for the next package-side BESTEST900 solver execution against digitized Clause 7.2 reference targets. It is not a numerical validation result and it is not cached-workbook equivalence because no BESTEST900 .xlsm workbook is available.",
    ])
    md_path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}
