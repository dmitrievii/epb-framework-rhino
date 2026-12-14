"""Input-schema validation helpers for ISO 52016-3."""

from __future__ import annotations

from pathlib import Path
import json
from typing import Any


def load_json_file(path: str | Path) -> dict[str, Any]:
    """
    Summary:
        Load a JSON file as a dictionary for schema validation or runner use.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: package runner infrastructure
        Annex: none
        Equation/Table: minimal_case.schema.json
        Audit ID: ISO52016-3-AUDIT-SCHEMA-LOAD
        Normative status: note

    Mathematical form:
        Read JSON text and decode it to a Python mapping.

    Parameters:
        path:
            Type: str | pathlib.Path
            Unit: path
            Meaning: File path to a JSON document.
            Valid range: Existing readable JSON file.
            Source: user input or package example

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: Parsed JSON object.

    Assumptions:
        - The top-level JSON document is an object.
        - File encoding is UTF-8.

    Sign convention:
        - Not applicable; this helper does not calculate signed physical quantities.

    Unit convention:
        - No physical unit conversion is performed.

    Applicability:
        - Valid for package examples and runner scripts.

    Limitations:
        - This is not a full JSON Schema engine.

    Raises:
        ValueError: If the parsed JSON document is not an object.
        json.JSONDecodeError: If the file is not valid JSON.
        FileNotFoundError: If the path does not exist.

    Examples:
        >>> load_json_file('examples/minimal_case_example.json')['case_id']
        'iso52016_3_v1_0_final_audit_validated'

    Tests:
        Unit tests:
            - tests/test_schemas.py::test_minimal_case_example_validates
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    with Path(path).open(encoding="utf-8") as handle:
        data = json.load(handle)
    if not isinstance(data, dict):
        raise ValueError("Top-level JSON document must be an object.")
    return data


def validate_minimal_case(data: dict[str, Any]) -> list[str]:
    """
    Summary:
        Validate the minimal v1.0 input case used by the runner.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.3, 6.7, 6.8.4 and Annex A/B interface placeholder
        Annex: A and B
        Equation/Table: minimal_case.schema.json
        Audit ID: ISO52016-3-AUDIT-SCHEMA-MINIMAL
        Normative status: note

    Mathematical form:
        Check required keys, fixed standard marker, hourly time-step marker, and core-equation demo input blocks.

    Parameters:
        data:
            Type: dict[str, Any]
            Unit: dimensionless
            Meaning: Parsed minimal case input.
            Valid range: Object matching schemas/minimal_case.schema.json.
            Source: user input or package example

    Returns:
        Type: list[str]
        Unit: dimensionless
        Meaning: Empty list if valid; otherwise a list of validation error messages.

    Assumptions:
        - v1.0 exposes selected equation calculations, control-table lookups, Annex C/time-history logic, Table 34 ventilated-cavity rules, Clause 6.10 performance indicators, Tables 7 to 17 metadata, Table 18 state-dimension metadata, and DAY/RAD/GLARE/DAYL mode derivation helpers, Clause 6.2 aggregation support and Clause 6.4.2 model classification but not a full ISO 52016-1 hourly thermal-zone solver.
        - Unit-bearing input fields remain explicit.

    Sign convention:
        - Positive irradiance and illuminance are incident on the adaptive envelope element.
        - Negative optical and solar inputs are rejected in validation or calculation functions.

    Unit convention:
        - Areas use m2 and timestep values use hours.
        - Core daylight quantities use W/m2, lm/W and lx.

    Applicability:
        - Valid for v1.0 package smoke testing and runner execution.

    Limitations:
        - This lightweight validator only covers the minimal schema used in v1.0.
        - It does not replace a full JSON Schema validator.

    Raises:
        TypeError: If data is not a dictionary.

    Examples:
        >>> validate_minimal_case({'case_id':'x','standard':'ISO 52016-3','calculation_mode':'core_equation_and_control_table_demo','time_step_h':1,'adaptive_element':{'element_id':'w1','area_m2':1.0},'core_equations':{}}) == []
        True

    Tests:
        Unit tests:
            - tests/test_schemas.py::test_minimal_case_example_validates
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not isinstance(data, dict):
        raise TypeError("data must be a dictionary")
    errors: list[str] = []
    required = ["case_id", "standard", "calculation_mode", "time_step_h", "adaptive_element"]
    for key in required:
        if key not in data:
            errors.append(f"Missing required key: {key}")
    if data.get("standard") != "ISO 52016-3":
        errors.append("standard must equal 'ISO 52016-3'")
    allowed_modes = {
        "audit_inventory_only",
        "core_equation_demo",
        "core_equation_and_control_table_demo",
        "control_table_demo",
        "annex_c_lookup_demo",
        "core_equation_control_and_annex_c_demo",
        "reference_control_state_demo",
        "time_history_control_demo",
        "ventilated_cavity_table34_demo",
        "performance_indicator_demo",
        "input_tables_7_to_17_demo",
        "state_dimension_table18_demo",
        "day_rad_glare_daylight_mode_derivation_demo",
        "time_aggregation_and_model_classification_demo",
        "ventilated_cavity_state_setup_demo",
        "detailed_model_convergence_check_demo",
    }
    if data.get("calculation_mode") not in allowed_modes:
        errors.append("calculation_mode must be one of the supported v1.0 modes")
    if data.get("time_step_h") != 1:
        errors.append("time_step_h must equal 1 for the ISO 52016-3 hourly basis")
    element = data.get("adaptive_element")
    if not isinstance(element, dict):
        errors.append("adaptive_element must be an object")
    else:
        if not element.get("element_id"):
            errors.append("adaptive_element.element_id is required")
        area = element.get("area_m2")
        if not isinstance(area, (int, float)) or area <= 0:
            errors.append("adaptive_element.area_m2 must be a positive number")
    if data.get("calculation_mode") in {"core_equation_demo", "core_equation_and_control_table_demo"}:
        core = data.get("core_equations")
        if core is not None and not isinstance(core, dict):
            errors.append("core_equations must be an object when provided")
    if data.get("calculation_mode") in {"control_table_demo", "core_equation_and_control_table_demo", "core_equation_control_and_annex_c_demo"}:
        control_lookup = data.get("control_lookup")
        if control_lookup is not None and not isinstance(control_lookup, dict):
            errors.append("control_lookup must be an object when provided")
    if data.get("calculation_mode") in {"annex_c_lookup_demo", "core_equation_control_and_annex_c_demo", "reference_control_state_demo"}:
        annex_c_lookup = data.get("annex_c_lookup")
        if annex_c_lookup is not None and not isinstance(annex_c_lookup, dict):
            errors.append("annex_c_lookup must be an object when provided")
    if data.get("calculation_mode") in {"reference_control_state_demo", "time_history_control_demo"}:
        reference_control_state = data.get("reference_control_state")
        if reference_control_state is not None and not isinstance(reference_control_state, dict):
            errors.append("reference_control_state must be an object when provided")
    if data.get("calculation_mode") == "time_history_control_demo":
        time_history_control = data.get("time_history_control")
        if not isinstance(time_history_control, dict):
            errors.append("time_history_control must be an object for time_history_control_demo")
        elif not isinstance(time_history_control.get("hourly_control_modes"), list) or not time_history_control.get("hourly_control_modes"):
            errors.append("time_history_control.hourly_control_modes must be a non-empty list")
    if data.get("calculation_mode") == "performance_indicator_demo":
        performance_indicators = data.get("performance_indicators")
        if not isinstance(performance_indicators, dict):
            errors.append("performance_indicators must be an object for performance_indicator_demo")
    if data.get("calculation_mode") == "ventilated_cavity_table34_demo":
        avf_control = data.get("ventilated_cavity_control")
        if not isinstance(avf_control, dict):
            errors.append("ventilated_cavity_control must be an object for ventilated_cavity_table34_demo")
        else:
            if avf_control.get("day_mode") not in {"DA", "NI"}:
                errors.append("ventilated_cavity_control.day_mode must be DA or NI")
            if avf_control.get("hc_mode") not in {"HE", "CO"}:
                errors.append("ventilated_cavity_control.hc_mode must be HE or CO")

    if data.get("calculation_mode") == "input_tables_7_to_17_demo":
        input_metadata_lookup = data.get("input_metadata_lookup")
        if not isinstance(input_metadata_lookup, dict):
            errors.append("input_metadata_lookup must be an object for input_tables_7_to_17_demo")
    if data.get("calculation_mode") == "state_dimension_table18_demo":
        state_dimension = data.get("state_dimension_table18")
        if not isinstance(state_dimension, dict):
            errors.append("state_dimension_table18 must be an object for state_dimension_table18_demo")

    if data.get("calculation_mode") == "day_rad_glare_daylight_mode_derivation_demo":
        mode_derivation = data.get("mode_derivation")
        if not isinstance(mode_derivation, dict):
            errors.append("mode_derivation must be an object for day_rad_glare_daylight_mode_derivation_demo")

    if data.get("calculation_mode") == "time_aggregation_and_model_classification_demo":
        aggregation = data.get("time_aggregation")
        classification = data.get("model_classification")
        if not isinstance(aggregation, dict):
            errors.append("time_aggregation must be an object for time_aggregation_and_model_classification_demo")
        if not isinstance(classification, dict):
            errors.append("model_classification must be an object for time_aggregation_and_model_classification_demo")

    if data.get("calculation_mode") == "ventilated_cavity_state_setup_demo":
        state_setup = data.get("ventilated_cavity_state_setup")
        if not isinstance(state_setup, dict):
            errors.append("ventilated_cavity_state_setup must be an object for ventilated_cavity_state_setup_demo")
        elif not isinstance(state_setup.get("states"), list) or not state_setup.get("states"):
            errors.append("ventilated_cavity_state_setup.states must be a non-empty list")

    if data.get("calculation_mode") == "detailed_model_convergence_check_demo":
        convergence = data.get("detailed_model_convergence_check")
        if not isinstance(convergence, dict):
            errors.append("detailed_model_convergence_check must be an object for detailed_model_convergence_check_demo")
        else:
            if "previous_property_values_by_id_same_unit" not in convergence:
                errors.append("detailed_model_convergence_check.previous_property_values_by_id_same_unit is required")
            if "current_property_values_by_id_same_unit" not in convergence:
                errors.append("detailed_model_convergence_check.current_property_values_by_id_same_unit is required")
    return errors
