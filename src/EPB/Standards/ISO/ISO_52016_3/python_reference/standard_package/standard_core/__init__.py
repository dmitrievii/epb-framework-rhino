"""Traceable audit package for selected ISO 52016-3 equations, tables and procedures."""

__version__ = "1.0.0"
__audit_version__ = "v1.0_final_audit_validated"

from .control import environmental_property_linear_hysteresis
from .control_modes import (
    day_mode_from_fixed_hours,
    day_mode_from_irradiance_threshold,
    day_mode_from_solar_height,
    day_mode_from_sunrise_sunset,
    daylight_mode_from_internal_desk_illuminance,
    glare_mode_from_external_illuminance,
    hc_mode_from_previous_day_needs,
    hc_mode_from_previous_day_outdoor_temperature,
    occ_mode_from_schedule,
    heat_flow_direction_simplified,
    rad_mode_from_annex_c_illuminance,
    rad_mode_from_annex_c_irradiance,
    rad_mode_with_hysteresis,
    tint_mode_from_operative_temperature,
)
from .user_behaviour import apply_user_behaviour_approach_1
from .reference_scenarios import (
    lookup_reference_control_state,
    qualitative_state_from_table_32,
    state_identifier_matches_modes,
)
from .time_history import (
    run_reference_control_time_history,
    summarize_reference_control_time_history,
)
from .annex_c import (
    corrected_extended_fraction,
    get_annex_c_radiation_threshold_klux,
    get_annex_c_state_position,
    list_annex_c_radiation_levels,
    list_annex_c_state_positions,
    load_annex_c_records,
    resolve_annex_c_state_table,
)
from .control_tables import (
    get_control_condition_event,
    get_control_sensor,
    get_control_type,
    get_reference_control_parameter,
    list_control_condition_events,
    list_control_sensors,
    list_control_types,
    list_reference_control_parameters,
    load_control_table_records,
)
from .daylight import (
    daylight_glare_probability,
    external_illuminance_from_irradiance,
    internal_desk_illuminance,
)

from .ventilated_cavity import (
    build_combined_state_id_with_ventilation,
    define_ventilation_state,
    list_avf_default_rules,
    lookup_avf_default_rule,
    select_avf_mode_from_table34,
    validate_ventilation_state_registry,
)

from .performance import (
    energy_need_difference,
    relative_difference_percent,
    temperature_exceedance_difference,
    temperature_exceedance_kh,
    weighted_mean_daylight_transmittance,
    weighted_mean_property,
    weighted_mean_solar_transmittance,
    weighted_mean_thermal_transmittance,
)
from .time_aggregation import (
    aggregate_hourly_outputs,
    count_hours_by_period,
    validate_hourly_timestamp_sequence,
    validate_hourly_time_step,
)
from .classification import classify_adaptive_element_model

from .solver import check_property_convergence

from .final_audit import run_final_audit, write_final_audit_reports

from .input_metadata import (
    get_input_data_metadata,
    get_ventilation_mode,
    get_ventilation_type,
    list_input_data_metadata,
    list_method_selection_template,
    list_ventilation_modes,
    list_ventilation_types,
    load_input_table_records,
    validate_input_value_against_metadata,
)

from .state_dimensions import (
    build_unique_state_id_from_dimensions,
    describe_annex_c_state_position_dimensions,
    get_annex_c_state_extension_mapping,
    get_shading_state_dimension,
    list_annex_c_state_extension_mappings,
    list_shading_state_dimensions,
    load_state_dimension_records,
    validate_shading_state_registry,
)

__all__ = [
    "day_mode_from_fixed_hours",
    "day_mode_from_irradiance_threshold",
    "day_mode_from_solar_height",
    "day_mode_from_sunrise_sunset",
    "daylight_mode_from_internal_desk_illuminance",
    "glare_mode_from_external_illuminance",
    "rad_mode_from_annex_c_illuminance",
    "rad_mode_from_annex_c_irradiance",
    "apply_user_behaviour_approach_1",
    "corrected_extended_fraction",
    "daylight_glare_probability",
    "environmental_property_linear_hysteresis",
    "external_illuminance_from_irradiance",
    "energy_need_difference",
    "get_annex_c_radiation_threshold_klux",
    "get_annex_c_state_position",
    "get_control_condition_event",
    "get_control_sensor",
    "get_control_type",
    "get_reference_control_parameter",
    "hc_mode_from_previous_day_needs",
    "hc_mode_from_previous_day_outdoor_temperature",
    "heat_flow_direction_simplified",
    "internal_desk_illuminance",
    "list_annex_c_radiation_levels",
    "list_annex_c_state_positions",
    "list_control_condition_events",
    "list_control_sensors",
    "list_control_types",
    "list_reference_control_parameters",
    "load_annex_c_records",
    "occ_mode_from_schedule",
    "load_control_table_records",
    "build_combined_state_id_with_ventilation",
    "define_ventilation_state",
    "select_avf_mode_from_table34",
    "lookup_avf_default_rule",
    "list_avf_default_rules",
    "validate_ventilation_state_registry",
    "lookup_reference_control_state",
    "qualitative_state_from_table_32",
    "rad_mode_with_hysteresis",
    "relative_difference_percent",
    "resolve_annex_c_state_table",
    "run_final_audit",
    "run_reference_control_time_history",
    "state_identifier_matches_modes",
    "summarize_reference_control_time_history",
    "temperature_exceedance_difference",
    "temperature_exceedance_kh",
    "tint_mode_from_operative_temperature",
    "weighted_mean_daylight_transmittance",
    "weighted_mean_property",
    "weighted_mean_solar_transmittance",
    "weighted_mean_thermal_transmittance",
    "get_input_data_metadata",
    "get_ventilation_mode",
    "get_ventilation_type",
    "list_input_data_metadata",
    "list_method_selection_template",
    "list_ventilation_modes",
    "list_ventilation_types",
    "load_input_table_records",
    "validate_input_value_against_metadata",
    "build_unique_state_id_from_dimensions",
    "describe_annex_c_state_position_dimensions",
    "get_annex_c_state_extension_mapping",
    "get_shading_state_dimension",
    "list_annex_c_state_extension_mappings",
    "list_shading_state_dimensions",
    "load_state_dimension_records",
    "validate_shading_state_registry",
    "aggregate_hourly_outputs",
    "classify_adaptive_element_model",
    "check_property_convergence",
    "count_hours_by_period",
    "validate_hourly_timestamp_sequence",
    "validate_hourly_time_step",
    "write_final_audit_reports",
]
