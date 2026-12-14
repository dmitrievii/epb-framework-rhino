"""Simplified-versus-detailed adaptive-envelope model classification for ISO 52016-3 Clause 6.4.2."""

from __future__ import annotations


def classify_adaptive_element_model(
    *,
    thermal_solar_daylight_properties_precalculated_by_state: bool,
    properties_independent_of_environmental_conditions: bool,
    thermal_mass_negligible: bool,
    secondary_solar_transmission_approximated_as_direct: bool,
    number_of_model_nodes: int,
    properties_depend_on_environmental_conditions: bool = False,
    has_more_than_two_layers_not_reducible_to_two_nodes: bool = False,
    additional_layer_temperature_required: bool = False,
    properties_depend_on_additional_layer_temperature: bool = False,
    contains_significant_thermal_mass_layer: bool = False,
) -> dict[str, object]:
    """
    Summary:
        Classify an adaptive building envelope element model as simplified or detailed.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.4.2
        Annex: none
        Equation/Table: unnumbered simplified/detailed model classification procedure
        Audit ID: ISO52016-3-PROC-002
        Normative status: normative

    Mathematical form:
        Simplified is allowed only if all simplified assumptions are true and detailed triggers are false; otherwise detailed is required.

    Parameters:
        thermal_solar_daylight_properties_precalculated_by_state:
            Type: bool
            Unit: dimensionless
            Meaning: Whether U, g and daylight properties can be provided as pre-calculated values for each state.
            Valid range: true or false.
            Source: product data/model declaration
        properties_independent_of_environmental_conditions:
            Type: bool
            Unit: dimensionless
            Meaning: Whether properties for a state are independent of temperature, sun position, cloudiness and irradiance due to fixed boundary conditions.
            Valid range: true or false.
            Source: model declaration
        thermal_mass_negligible:
            Type: bool
            Unit: dimensionless
            Meaning: Whether adaptive-element thermal mass is neglected for the model.
            Valid range: true or false.
            Source: model declaration
        secondary_solar_transmission_approximated_as_direct:
            Type: bool
            Unit: dimensionless
            Meaning: Whether secondary solar energy transmission is approximated as direct contribution to the thermal zone.
            Valid range: true or false.
            Source: model declaration
        number_of_model_nodes:
            Type: int
            Unit: count
            Meaning: Number of thermal nodes in the adaptive-element model.
            Valid range: Positive integer; simplified model requires no more than two nodes.
            Source: model topology
        properties_depend_on_environmental_conditions:
            Type: bool
            Unit: dimensionless
            Meaning: Whether thermal or solar properties for a given state depend on actual environmental conditions.
            Valid range: true or false.
            Source: model declaration
        has_more_than_two_layers_not_reducible_to_two_nodes:
            Type: bool
            Unit: dimensionless
            Meaning: Whether layers exceed the simplified two-node representation and cannot be mathematically reduced.
            Valid range: true or false.
            Source: model topology
        additional_layer_temperature_required:
            Type: bool
            Unit: dimensionless
            Meaning: Whether the temperature of an additional layer is needed as input to the calculation/control.
            Valid range: true or false.
            Source: model topology/control declaration
        properties_depend_on_additional_layer_temperature:
            Type: bool
            Unit: dimensionless
            Meaning: Whether properties depend on temperature of an additional layer, including an air layer in a cavity.
            Valid range: true or false.
            Source: model declaration
        contains_significant_thermal_mass_layer:
            Type: bool
            Unit: dimensionless
            Meaning: Whether the element contains a layer with significantly higher mass than glazing or blind layers.
            Valid range: true or false.
            Source: product/model declaration

    Returns:
        Type: dict[str, object]
        Unit: classification
        Meaning: Model type, simplified-assumption status, detailed-trigger status and traceable reason codes.

    Assumptions:
        - The caller supplies explicit model-declaration flags; the function does not infer product physics from names.
        - A conservative detailed classification is returned when the simplified assumptions are not all satisfied.

    Sign convention:
        - Not applicable; the procedure classifies model topology and assumptions.

    Unit convention:
        - Node count is dimensionless.
        - No physical unit conversion is performed.

    Applicability:
        - Valid for deciding whether ISO 52016-3 simplified state properties or a detailed external model interface is required.

    Limitations:
        - Does not calculate U-values, g-values, daylight transmittance, cavity airflow or node temperatures.
        - Does not decide whether product-specific manufacturer data are sufficient.

    Raises:
        ValueError: If number_of_model_nodes is not a positive integer.

    Examples:
        >>> classify_adaptive_element_model(thermal_solar_daylight_properties_precalculated_by_state=True, properties_independent_of_environmental_conditions=True, thermal_mass_negligible=True, secondary_solar_transmission_approximated_as_direct=True, number_of_model_nodes=2)['model_type']
        'simplified'

    Tests:
        Unit tests:
            - tests/test_time_aggregation_and_classification.py::test_classify_adaptive_element_model_simplified
            - tests/test_time_aggregation_and_classification.py::test_classify_adaptive_element_model_detailed_for_environmental_dependence
            - tests/test_time_aggregation_and_classification.py::test_classify_adaptive_element_model_rejects_zero_nodes
        Validation cases:
            - none_in_v0_13

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not isinstance(number_of_model_nodes, int) or number_of_model_nodes <= 0:
        raise ValueError("number_of_model_nodes must be a positive integer")

    simplified_checks = {
        "properties_precalculated_by_state": bool(thermal_solar_daylight_properties_precalculated_by_state),
        "properties_independent_of_environmental_conditions": bool(properties_independent_of_environmental_conditions),
        "thermal_mass_negligible": bool(thermal_mass_negligible),
        "secondary_solar_transmission_approximated_as_direct": bool(secondary_solar_transmission_approximated_as_direct),
        "number_of_model_nodes_not_greater_than_two": number_of_model_nodes <= 2,
    }
    detailed_triggers = {
        "properties_depend_on_environmental_conditions": bool(properties_depend_on_environmental_conditions),
        "more_than_two_layers_not_reducible_to_two_nodes": bool(has_more_than_two_layers_not_reducible_to_two_nodes),
        "additional_layer_temperature_required": bool(additional_layer_temperature_required),
        "properties_depend_on_additional_layer_temperature": bool(properties_depend_on_additional_layer_temperature),
        "contains_significant_thermal_mass_layer": bool(contains_significant_thermal_mass_layer),
        "number_of_model_nodes_greater_than_two": number_of_model_nodes > 2,
    }
    failed_simplified_assumptions = [key for key, passed in simplified_checks.items() if not passed]
    active_detailed_triggers = [key for key, active in detailed_triggers.items() if active]
    if not failed_simplified_assumptions and not active_detailed_triggers:
        model_type = "simplified"
        reason_codes = ["all_simplified_assumptions_satisfied"]
    else:
        model_type = "detailed"
        reason_codes = active_detailed_triggers + [f"simplified_assumption_failed:{item}" for item in failed_simplified_assumptions]
    return {
        "model_type": model_type,
        "simplified_assumptions": simplified_checks,
        "detailed_triggers": detailed_triggers,
        "reason_codes": reason_codes,
        "requires_precalculated_state_properties": model_type == "simplified",
        "requires_detailed_component_model_interface": model_type == "detailed",
        "standard_reference": "ISO 52016-3:2023 Clause 6.4.2",
    }
