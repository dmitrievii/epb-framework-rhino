import copy
import math
import statistics
import numpy as np
import pandas as pd
import json

# --------------------------------------------------------------------------
# TEMPLATE AND DEFAULTS (TRANSLATED TO ENGLISH)
# This section defines the master structure for a zone profile and the
# default values that are applied to all zones unless overridden.
# --------------------------------------------------------------------------

_PROFILE_TEMPLATE = {
    'base': {
        "dimensions": {
            # -------------------------------------------------------------------------
            # Room Dimensions (Geometry)
            # -------------------------------------------------------------------------
            "room_length": None,  # Room length, m
            "room_depth": None,  # Room depth, m
            "room_height": None,  # Room height, m
            "net_floor_area": None,  # Net floor area, m²
            "external_walls": None,  # Number of external walls for facade area
            "external_walls_length": None,  # Number of external walls along the length
            "external_walls_depth": None,  # Number of external walls along the depth
            "gross_to_net_factor": None,  # Conversion factor from gross to net facade area
            "thermal_envelope_area": None,  # Thermal building envelope area, m²
            "glass_percentage": None,  # Glass percentage, %
            "glass_area": None,  # Glass area, m²
            "reduction_factor_window_frame": None,  # Reduction factor for window frames
            "window_to_gross_facade_ratio": None,  # Window percentage of the gross facade
            "window_area": None,  # Window area, m²
            "opaque_area": None,  # Opaque envelope area, m²
            "glass_to_floor_ratio": None,
        },
        "building_physics": {
            # -------------------------------------------------------------------------
            # Building Physics Properties
            # -------------------------------------------------------------------------
            "type": None,
            "u_value_window": None,
            "u_value_opaque_components": None,
            "g_value_glazing": None,
            "g_value_total": None,
            "light_transmission_factor": None,  # Light transmission factor of glazing
            "reduction_factor_solar_gains": None,  # Reduction factor for solar heat gains
            "shading_activation_threshold": None,  # Solar radiation threshold for activating sun protection, W/m²
            "heat_storage_capacity": None,  # Heat storage capacity of the room, Wh/(m²K)
            "thermal_bridge_surcharge": None,  # Thermal bridge surcharge on the overall U-value of the facade, 10%
        },
        "climate": {
            # -------------------------------------------------------------------------
            # Room Climate Setpoints
            # -------------------------------------------------------------------------
            "design_temperature": {"cooling_case": None, "heating_case": None},  # Room design temperature, °C
            "average_temperature": {"cooling_case": None, "heating_case": None},  # Average room temperature, °C
            "relative_humidity": {"cooling_case": None, "heating_case": None},  # Relative room air humidity, %
            "air_velocity": {"cooling_case": None, "heating_case": None},  # Average air velocity, m/s
        },
        "people": {
            # -------------------------------------------------------------------------
            # Occupancy
            # -------------------------------------------------------------------------
            "area_per_person": None,  # Area per person, m²/person
            "occupancy_density": None,  # 1 / area_per_person, person/m²
            "activity_level": None,  # Activity level, met
            "co2_emission": None,
            # The metabolic CO2 emission of a single individual person is typically assumed to be 17 l/(h·met).
            "clothing": {"cooling_case": None, "heating_case": None},  # Thermal insulation of clothing, clo
            "total_heat_emission": None,  # Total heat emission, W/person
            "sensible_heat_emission": {"cooling_case": None, "heating_case": None},  # Sensible heat emission, W/person
            "specific_sensible_heat_emission": None,  # Sensible heat emission, W/m²
            "moisture_production_person": {"cooling_case": None, "heating_case": None},
            # Moisture production from people, g/h
            "moisture_production_non_person": None,  # Moisture sources (excluding people), g/(h·m²)
            "schedule_occupancy": None,  # 24h schedule
            "schedule_occupancy_sensible_heat_emission": None,  # Sensible heat emission, W/m²
            "occupancy_usage_hours": None,  # [h], usage hours
            "occupancy_full_load_hours": None,  # [h], full-load hours
        },
        "calendar": {
            # -------------------------------------------------------------------------
            # Calendar
            # -------------------------------------------------------------------------
            "days_off_per_week": None,  # Non-operational days per week
            "non_usage_days_per_year": None,
            "usage_days_per_year": None,  # Operational days per year
            "monthly_simultaneous_profile": None,  # Annual profile
            "simultaneous_factor": None,
        },
        "equipment": {
            # -------------------------------------------------------------------------
            # Equipment and Process Loads
            # -------------------------------------------------------------------------
            "electrical_power_equipment": None,  # Electricity demand from appliance, W/m²
            "process_systems_power": None,  # Electricity demand from process equipment, W/m²
            "heat_gain_equipment": None,  # Heat gain from equipment
            "schedule_equipment": None,  # 24h schedule
            "schedule_equipment_power": None,
            "schedule_equipment_heat": None,
            "equipment_steady_state_load": None,  # Performance outside of the usage period
            "equipment_day_full_load_hours": None,  # [h], usage hours on a workday
            "equipment_off_day_full_load_hours": None,  # [h], usage hours on a day off
            "equipment_daily_energy": None,  # [Wh/(m²·day)]
            "equipment_annual_hours": None,  # [h/year]
            "equipment_annual_energy": None,  # [Wh/(m²·year)]
            "process_annual_energy": None,  # [Wh/(m²·year)]
            "equipment_process_annual_energy": None,  # [Wh/(m²·year)]
        },
        "lighting": {
            # -------------------------------------------------------------------------
            # Lighting (per SIA 387/4)
            # -------------------------------------------------------------------------
            "illuminance": None,  # Illuminance level, lx
            "correction_factor_k0": None,  # Correction factor k0
            "lamp_luminous_efficacy": None,
            "reference_illuminance": None,  # Reference illuminance, lx
            "evaluation_plane": None,  # Height of the working/evaluation plane, m
            "room_index": None,  # Room index
            "room_efficiency_factor": None,  # Room utilization factor for lighting
            "maintenance_factor": None,  # Lighting maintenance factor
            "lamp_luminous_efficacy": None,  # lm/W
            "is_residential": None,
            "is_server_or_cooling": None,
            "usage_hours_day": None,  # Usage hours per day (daytime)
            "usage_hours_night": None,  # Usage hours per day (nighttime)
            "usage_hours_total": None,
            "usage_hours_total_profile": None,
            "power_lighting": None,  # Lighting power density, W/m²
            "schedule_lighting": None,  # 24h schedule
            "lighting_annual_hours": None,  # [h/year]
            "lighting_annual_energy": None,  # [Wh/(m²·year)]
        },
        "daylight": {
            # -------------------------------------------------------------------------
            # Daylight (per SIA 387/4)
            # -------------------------------------------------------------------------
            "presence_type": None,  # Presence type (DP/NP/SP)
            "correction_factor_presence_control": None,  # Correction factor for presence control
            "simultaneity_factor": None,  # Simultaneity factor for lighting usage
            "k_t_light": None,  # Correction factor for light transmission level
            "h_st_light": None,  # Height of window lintel
            "k_li_light": None,  # Correction factor for window lintel
            "a_b_light": None,  # Balcony depth
            "k_b_light": None,  # Correction factor for balcony
            "k_sur_light": None,  # Correction factor for horizon shading
            "glass_ratio_max_daylight": None,
            # Glass-to-floor ratio above which no further reduction in full-load hours occurs
            "t_light_min": None,  # Minimum full-load hours
            "t_light_11": None,  # Full-load hours for an 11h day
            "t_light_present": None,  # Full-load hours considering presence
        },
        "ventilation": {
            # -------------------------------------------------------------------------
            # Ventilation (per SIA 382/1)
            # -------------------------------------------------------------------------
            "indoor_air_quality_category": None,  # Category of indoor air quality (1-4)
            "emission_category": None,
            # LPB 1 “very low-polluted“, LPB 2 “low-polluted“, LPB 3 “non-low polluted building”
            "max_co2_concentration": None,  # Max CO2 concentration (above outdoor)
            "ventilation_rate_person": None,  # Ventilation rate to reduce CO2 due to occupancy
            "ventilation_rate_non_person": None,  # Ventilation rate due to pre-defined air rate for building emissions
            "ventilation_rate_building": None,  # Ventilation rate due to building emissions
            "ventilation_rate_total": None,  # Total required ventilation rate
            "hygiene_related_outdoor_air_flow": None,  # Hygiene-related outdoor air volume flow
            "process_related_outdoor_air_flow": None,  # Process-related outdoor air volume flow
            "ventilation_power": None,  # Electricity power for ventilation system, W/m²
            "schedule_ventilation": None,
            "schedule_ventilation_air": None,
            "schedule_ventilation_power": None,
            "airflow_control_strategy": None,  # Control strategy (e.g., single-stage, variable)
            "ventilation_control_type": None,
            "ventilation_full_load_hours": None,  # [h], usage hours
            "ventilation_annual_hours": None,  # [h/year]
            "ventilation_electricity_annual_hours": None,  # [h/year]
            "ventilation_annual_power": None,  # [Wh/(m²·year)]
            "fan_power": None,  # [Wh/(m³/h)]
            "heat_recovery_efficiency": None,
            "heat_recovery_system_efficiency": None,
        },
        "water": {
            # -------------------------------------------------------------------------
            # Water and Domestic Hot Water (DHW - per SIA 385/2)
            # -------------------------------------------------------------------------
            "reference_unit": None,  # Reference unit for DHW calculation
            "dhw_demand_per_unit_l_d": None,  # DHW demand per reference unit
            "units_per_person": None,  # Number of reference units per person
            "water_to_dhw_ratio": None,  # DHW demand per person

            # calculation assumptions
            "hot_water_temperature_c": 60.0,
            "cold_water_temperature_c": 10.0,

            # derived values
            "dhw_demand_per_person_l_d": None,
            "water_demand_per_person_l_d": None,
            "annual_dhw_volume_l_m2_year": None,
            "annual_water_volume_l_m2_year": None,
            "annual_dhw_energy_kwh_m2_year": None
        }
    },
    'overrides': {
        'Standard': {},
        'Target': {},
        'Existing': {},
    }
}

_PROFILE_DEFAULTS = {
    'base': {
        **copy.deepcopy(_PROFILE_TEMPLATE['base']),
        "dimensions": {
            **copy.deepcopy(_PROFILE_TEMPLATE['base']["dimensions"]),
            "room_height": 3.0,
            "gross_to_net_factor": 0.85,
            "reduction_factor_window_frame": 0.75,
        },
        "building_physics": {
            **copy.deepcopy(_PROFILE_TEMPLATE['base']["building_physics"]),
            "light_transmission_factor": 0.70,
            "reduction_factor_solar_gains": 0.90,
            "shading_activation_threshold": 90,
            "thermal_bridge_surcharge": 0.10,
        },
        "climate": {
            **copy.deepcopy(_PROFILE_TEMPLATE['base']["climate"]),
            "design_temperature": {"cooling_case": 26.0, "heating_case": 21.0},
            "average_temperature": {"cooling_case": 25.0, "heating_case": 22.0},
            "relative_humidity": {"cooling_case": 60.0, "heating_case": 30.0},
        },
        "people": {
            **copy.deepcopy(_PROFILE_TEMPLATE['base']["people"]),
            "area_per_person": 0.0,
            "clothing": {"cooling_case": 0.5, "heating_case": 1.0},
            "occupancy_density": 0.0,
            "activity_level": 1.2,
            "moisture_production_non_person": 0.5,
        },
        "calendar": {
            **copy.deepcopy(_PROFILE_TEMPLATE['base']["calendar"]),
            "monthly_simultaneous_profile": [0.8] * 12,
        },
        "equipment": {
            **copy.deepcopy(_PROFILE_TEMPLATE['base']["equipment"]),
        },
        "lighting": {
            **copy.deepcopy(_PROFILE_TEMPLATE['base']["lighting"]),
            "correction_factor_k0": 1.0,
            "maintenance_factor": 0.8,
            "evaluation_plane": 0.75,
            "is_residential": False,
            "is_server_or_cooling": False,
        },
        "daylight": {
            **copy.deepcopy(_PROFILE_TEMPLATE['base']["daylight"]),
            "simultaneity_factor": 1.0,
            "h_st_light": 0.2,
            "a_b_light": 0.0,
            "k_sur_light": 1.0,
        },
        "ventilation": {
            **copy.deepcopy(_PROFILE_TEMPLATE['base']["ventilation"]),
            "indoor_air_quality_category": 2,
            "emission_category": 2,
            "process_related_outdoor_air_flow": 0.0,
            "ventilation_rate_non_person": 0.0,
        },
        "water": {
            **copy.deepcopy(_PROFILE_TEMPLATE['base']["water"]),
            "reference_unit": "Person",
            "units_per_person": 1.0,
            "water_to_dhw_ratio": 20.0,
        }
    },
    'overrides': {
        'Standard': {
            "building_physics": {
                "type": "Standard",
                "u_value_window": 1.0,
                "u_value_opaque_components": 0.17,
                "g_value_glazing": 0.5,
                "g_value_total": 0.14,
            },
            "equipment": {
                "process_systems_power": 0.0,
            },
            "lighting": {
                "lamp_luminous_efficacy": 90.0
            },
            "daylight": {
                "correction_factor_presence_control": 1.0,
                "k_c_light": 2.0,
                "k_re_light": 1.1,
                "k_sp1_light": 1.2,
                "k_sp2_light": 1.2,
            },
            "ventilation": {
                "infiltration": 0.15,
                "fan_power": 0.55,
                "heat_recovery_efficiency": 0.73,
                "heat_recovery_system_efficiency": 0.70,
            },
        },
        'Target': {
            "building_physics": {
                "type": "Target",
                "u_value_window": 0.8,
                "u_value_opaque_components": 0.10,
                "g_value_glazing": 0.5,
                "g_value_total": 0.10,
            },
            "equipment": {
                "process_systems_power": 0.0,
            },
            "lighting": {
                "lamp_luminous_efficacy": 130.0
            },
            "daylight": {
                "k_c_light": 1.0,
                "k_re_light": 1.0,
                "k_sp1_light": 1.0,
                "k_sp2_light": 1.0,
            },
            "ventilation": {
                "infiltration": 0.15,
                "fan_power": 0.34,
                "heat_recovery_efficiency": 0.78,
                "heat_recovery_system_efficiency": 0.75,
            },
        },
        'Existing': {
            "building_physics": {
                "type": "Existing",
                "u_value_window": 1.5,
                "u_value_opaque_components": 0.8,
                "g_value_glazing": 0.65,
                "g_value_total": 0.20,
            },
            "equipment": {
                "process_systems_power": 0.0,
            },
            "lighting": {
                "lamp_luminous_efficacy": 70.0
            },
            "daylight": {
                "correction_factor_presence_control": 1.0,
                "k_c_light": 2.0,
                "k_re_light": 1.1,
                "k_sp1_light": 1.2,
                "k_sp2_light": 1.2,
            },
            "ventilation": {
                "infiltration": 0.30,
                "fan_power": 0.91,
                "heat_recovery_efficiency": 0.50,
                "heat_recovery_system_efficiency": 0.50,
            },
        },
    }
}


def create_zone_profile(base_profile, overrides):
    """Helper function to deep-merge a base profile with specific overrides."""
    zone = copy.deepcopy(base_profile)
    for key, value in overrides.items():
        if isinstance(value, dict) and key in zone:
            # This is a deep update for nested dictionaries
            for sub_key, sub_value in value.items():
                if isinstance(sub_value, dict) and sub_key in zone[key]:
                    zone[key][sub_key].update(sub_value)
                else:
                    zone[key][sub_key] = sub_value
        else:
            zone[key] = value
    return zone


# --------------------------------------------------------------------------
# ZONES DATABASE
# This dictionary contains all zone profiles.
# --------------------------------------------------------------------------

ZONES = {
    "1.01 Residential MFH": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 4.0, "room_depth": 5.0, "room_height": 2.5, "external_walls": 2.0,
                               "glass_percentage": 30.0},
                "building_physics": {"heat_storage_capacity": 120},
                "climate": {},
                "people": {"area_per_person": 35.0,
                           "schedule_occupancy": [1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 0.6, 0.4, 0.0, 0.0, 0.0, 0.0, 0.8, 0.4,
                                                  0.0, 0.0, 0.0, 0.4, 0.8, 0.8, 0.8, 1.0, 1.0, 1.0]},
                "calendar": {"days_off_per_week": 0},
                "equipment": {
                    "schedule_equipment": [0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.8, 0.2, 0.2, 0.2, 0.2, 0.2, 0.8, 0.2, 0.2,
                                           0.2, 0.2, 0.2, 0.8, 1.0, 0.2, 0.2, 0.2, 0.2]},
                "lighting": {"illuminance": 150, "is_residential": True},
                "daylight": {"presence_type": "DP", "simultaneity_factor": 0.5},
                "ventilation": {},
                "water": {
                    "dhw_demand_per_unit_l_d": 35.0,
                    "water_to_dhw_ratio": 4.0,
                }
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 10.0},
                                             "ventilation": {"fan_power": 0.560}}),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 5.0}, }),
            # 'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'], {"equipment": {"electrical_power_equipment": 12.0}, "ventilation": {"airflow_control_strategy": "kein", "fan_power": 0.550}}),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 12.0},
                                             "ventilation": {"airflow_control_strategy": "kein", "fan_power": 0.0,
                                                             "heat_recovery_efficiency": 0.0,
                                                             "heat_recovery_system_efficiency": 0.0, }}),
        }
    },
    "1.02 Residential SFH": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 4.0, "room_depth": 5.0, "room_height": 2.5, "external_walls": 3.0,
                               "glass_percentage": 30.0},
                "building_physics": {"heat_storage_capacity": 120},
                "climate": {},
                "people": {"area_per_person": 50.0,
                           "schedule_occupancy": [1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 0.6, 0.4, 0.0, 0.0, 0.0, 0.0, 0.8, 0.4,
                                                  0.0, 0.0, 0.0, 0.4, 0.8, 0.8, 0.8, 1.0, 1.0, 1.0]},
                "calendar": {"days_off_per_week": 0},
                "equipment": {
                    "schedule_equipment": [0.1, 0.1, 0.1, 0.1, 0.1, 0.2, 0.8, 0.2, 0.1, 0.1, 0.1, 0.1, 0.8, 0.2, 0.1,
                                           0.1, 0.1, 0.2, 0.8, 1.0, 0.2, 0.2, 0.2, 0.1]},
                "lighting": {"illuminance": 150, "is_residential": True},
                "daylight": {"presence_type": "DP", "simultaneity_factor": 0.5},
                "water": {
                    "dhw_demand_per_unit_l_d": 40.0,
                    "water_to_dhw_ratio": 4.0,
                }
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 10.0},
                                             "ventilation": {"fan_power": 0.410}}),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 5.0},
                                           "ventilation": {"fan_power": 0.223}}),
            # 'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'], {"equipment": {"electrical_power_equipment": 12.0}, "ventilation": {"airflow_control_strategy": "kein", "fan_power": 0.400}}),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 12.0},
                                             "ventilation": {"airflow_control_strategy": "kein", "fan_power": 0.0,
                                                             "heat_recovery_efficiency": 0.0,
                                                             "heat_recovery_system_efficiency": 0.0, }}),
        }
    },
    "2.01 Hotel Room": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 4.0, "room_depth": 5.0, "room_height": 2.5, "external_walls": 2.0,
                               "glass_percentage": 30.0},
                "building_physics": {"heat_storage_capacity": 120},
                "climate": {},
                "people": {"area_per_person": 15.0,
                           "schedule_occupancy": [1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 0.8, 0.4, 0.2, 0.0, 0.0, 0.0, 0.0, 0.0,
                                                  0.0, 0.0, 0.0, 0.2, 0.4, 0.6, 0.8, 0.8, 1.0, 1.0]},
                "calendar": {"days_off_per_week": 0, "monthly_simultaneous_profile": [0.7] * 12, },
                "equipment": {
                    "schedule_equipment": [0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.4, 0.8, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2,
                                           0.2, 0.2, 0.2, 0.4, 1.0, 0.6, 0.4, 0.2, 0.2]},
                "lighting": {"illuminance": 50, "correction_factor_k0": 6.0, "is_residential": True},
                "daylight": {"presence_type": "DP", "simultaneity_factor": 0.5},
                "water": {
                    "dhw_demand_per_unit_l_d": 40.0,
                    "water_to_dhw_ratio": 4.0,
                }
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 12.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 6.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 18.0}, }),
        }
    },
    "2.02 Reception, Lobby": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 12.0, "room_depth": 12.0, "room_height": 4.0, "external_walls": 2.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 102},
                "climate": {},
                "people": {"area_per_person": 5.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.1, 0.1, 0.5, 1.0, 1.0, 0.5, 0.5, 0.5, 0.5, 0.5,
                                                  0.5, 0.5, 0.5, 1.0, 1.0, 1.0, 0.5, 0.5, 0.5, 0.1]},
                "calendar": {"days_off_per_week": 0, "monthly_simultaneous_profile": [0.7] * 12, },
                "equipment": {
                    "schedule_equipment": [0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.5, 1.0, 1.0, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5,
                                           0.5, 0.5, 1.0, 1.0, 1.0, 0.5, 0.5, 0.5, 0.1]},
                "lighting": {"illuminance": 300},
                "daylight": {"presence_type": "DP", "simultaneity_factor": 1.0},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 7.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 3.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 15.0}, }),
        }
    },
    "3.01 Office (Cellular, Group)": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 6.0, "room_depth": 6.0, "room_height": 3.0, "external_walls": 2.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 112},
                "climate": {},
                "people": {"area_per_person": 14.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.2, 0.6, 1.0, 1.0, 0.8, 0.4, 0.6,
                                                  1.0, 0.8, 0.6, 0.2, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 2},
                "equipment": {
                    "schedule_equipment": [0.3, 0.3, 0.3, 0.3, 0.3, 0.3, 0.3, 0.3, 0.6, 0.8, 1.0, 0.8, 0.4, 0.6, 1.0,
                                           0.8, 0.6, 0.3, 0.3, 0.3, 0.3, 0.3, 0.3, 0.3]},
                "lighting": {"illuminance": 500},
                "daylight": {"presence_type": "NP", "simultaneity_factor": 1.0},
                "water": {
                    "dhw_demand_per_unit_l_d": 3.0,
                }
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 11.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 6.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 18.0}, }),
        }
    },
    "3.02 Office (Open Plan)": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 12.0, "room_depth": 12.0, "room_height": 3.0, "external_walls": 3.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 99},
                "climate": {},
                "people": {"area_per_person": 10.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.2, 0.6, 1.0, 1.0, 0.8, 0.4, 0.6,
                                                  1.0, 0.8, 0.6, 0.2, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 2},
                "equipment": {
                    "schedule_equipment": [0.3, 0.3, 0.3, 0.3, 0.3, 0.3, 0.3, 0.3, 0.6, 0.8, 1.0, 0.8, 0.4, 0.6, 1.0,
                                           0.8, 0.6, 0.3, 0.3, 0.3, 0.3, 0.3, 0.3, 0.3]},
                "lighting": {"illuminance": 500},
                "daylight": {"presence_type": "NP", "simultaneity_factor": 1.0},
                "water": {
                    "dhw_demand_per_unit_l_d": 3.0,
                }
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 15.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 10.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 20.0}, }),
        }
    },
    "3.03 Meeting Room": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 6.0, "room_depth": 6.0, "room_height": 3.0, "external_walls": 2.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 112},
                "climate": {},
                "people": {"area_per_person": 3.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.6, 1.0, 0.4, 0.0, 0.0,
                                                  0.6, 1.0, 0.4, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 2},
                "equipment": {
                    "schedule_equipment": [0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.6, 1.0, 0.4, 0.1, 0.1, 0.6,
                                           1.0, 0.4, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1]},
                "lighting": {"illuminance": 500},
                "daylight": {"presence_type": "NP", "simultaneity_factor": 1.0},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 8.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 4.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 12.0}, }),
        }
    },
    "3.04 Counter Hall, Reception": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 12.0, "room_depth": 12.0, "room_height": 4.0, "external_walls": 2.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 102},
                "climate": {"design_temperature": {"cooling_case": 26.0, "heating_case": 20}},
                "people": {"area_per_person": 12.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.2, 0.6, 1.0, 1.0, 0.8, 0.4, 0.6,
                                                  1.0, 0.8, 0.6, 0.2, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 2},
                "equipment": {
                    "schedule_equipment": [0.3, 0.3, 0.3, 0.3, 0.3, 0.3, 0.3, 0.3, 0.6, 0.8, 1.0, 0.8, 0.4, 0.6, 1.0,
                                           0.8, 0.6, 0.3, 0.3, 0.3, 0.3, 0.3, 0.3, 0.3]},
                "lighting": {"illuminance": 300, "evaluation_plane": 0.05},
                "daylight": {"presence_type": "DP", "simultaneity_factor": 1.0},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 4.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 2.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 10.0}, }),
        }
    },
    "4.01 Classroom": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 10.0, "room_depth": 7.0, "room_height": 3.0, "external_walls": 3.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 106},
                "climate": {},
                "people": {"area_per_person": 4.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.4, 0.6, 1.0, 1.0, 0.8, 0.2, 0.6,
                                                  1.0, 0.8, 0.8, 0.4, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 2,
                             "monthly_simultaneous_profile": [0.8, 0.6, 0.9, 0.6, 0.8, 1.0, 0.0, 0.6, 1.0, 0.6, 0.9,
                                                              0.6]},
                "equipment": {
                    "schedule_equipment": [0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.4, 0.6, 0.8, 1.0, 0.8, 0.2, 0.6, 1.0,
                                           0.8, 0.8, 0.4, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1]},
                "lighting": {"illuminance": 500},
                "daylight": {"presence_type": "NP", "simultaneity_factor": 1.0},
                "water": {"dhw_demand_per_unit_l_d": 1.5},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 8.0},
                                             "ventilation": {"fan_power": 0.340}}),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 4.0},
                                           "ventilation": {"fan_power": 0.223}}),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 12.0},
                                             "ventilation": {"airflow_control_strategy": "kein", "fan_power": 0.550}}),
        }
    },
    "4.02 Staff Room": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 6.0, "room_depth": 6.0, "room_height": 3.0, "external_walls": 3.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 116},
                "climate": {},
                "people": {"area_per_person": 4.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.5, 0.5, 0.5, 0.5, 0.5, 1.0, 0.5,
                                                  0.5, 0.5, 0.5, 0.5, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 2,
                             "monthly_simultaneous_profile": [0.8, 0.6, 0.9, 0.6, 0.8, 1.0, 0.0, 0.6, 1.0, 0.6, 0.9,
                                                              0.6]},
                "equipment": {
                    "schedule_equipment": [0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.4, 0.6, 0.8, 1.0, 0.8, 0.2, 0.6, 1.0,
                                           0.8, 0.8, 0.4, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1]},
                "lighting": {"illuminance": 300},
                "daylight": {"presence_type": "NP", "simultaneity_factor": 1.0},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 4.0},
                                             "ventilation": {"fan_power": 0.340}}),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 2.0},
                                           "ventilation": {"fan_power": 0.223}}),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 6.0},
                                             "ventilation": {"airflow_control_strategy": "kein", "fan_power": 0.550}}),
        }
    },
    "4.03 Library": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 12.0, "room_depth": 12.0, "room_height": 3.0, "external_walls": 3.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 99},
                "climate": {"relative_humidity": {"cooling_case": 60, "heating_case": 40}},
                "people": {"area_per_person": 5.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.5, 0.5, 0.5, 0.5, 0.5, 1.0, 0.5,
                                                  0.5, 0.5, 0.5, 0.5, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 2,
                             "monthly_simultaneous_profile": [0.8, 0.6, 0.9, 0.6, 0.8, 1.0, 0.0, 0.6, 1.0, 0.6, 0.9,
                                                              0.6]},
                "equipment": {
                    "schedule_equipment": [0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.4, 0.6, 0.8, 1.0, 0.8, 0.2, 0.6, 1.0,
                                           0.8, 0.8, 0.4, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1]},
                "lighting": {"illuminance": 300},
                "daylight": {"presence_type": "NP", "simultaneity_factor": 1.0},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 2.0},
                                             "ventilation": {"fan_power": 0.340}}),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 1.0},
                                           "ventilation": {"fan_power": 0.223}}),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 3.0},
                                             "ventilation": {"airflow_control_strategy": "kein", "fan_power": 0.550}}),
        }
    },
    "4.04 Lecture Hall": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 12.0, "room_depth": 12.0, "room_height": 3.0, "external_walls": 3.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 99},
                "climate": {},
                "people": {"area_per_person": 3.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.4, 0.6, 1.0, 1.0, 0.8, 0.2, 0.6,
                                                  1.0, 0.8, 0.8, 0.4, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 2,
                             "monthly_simultaneous_profile": [0.8, 0.6, 0.9, 0.6, 0.8, 1.0, 0.0, 0.6, 1.0, 0.6, 0.9,
                                                              0.6]},
                "equipment": {
                    "schedule_equipment": [0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.4, 0.6, 0.8, 1.0, 0.8, 0.2, 0.6, 1.0,
                                           0.8, 0.8, 0.4, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2]},
                "lighting": {"illuminance": 500},
                "daylight": {"presence_type": "NP", "simultaneity_factor": 1.0},
                "water": {"dhw_demand_per_unit_l_d": 1.5},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 20.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 10.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 30.0}, }),
        }
    },
    "4.05 Specialized Classroom": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 10.0, "room_depth": 7.0, "room_height": 3.0, "external_walls": 3.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 106},
                "climate": {},
                "people": {"area_per_person": 5.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.4, 0.6, 1.0, 1.0, 0.8, 0.2, 0.6,
                                                  1.0, 0.8, 0.8, 0.4, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 2,
                             "monthly_simultaneous_profile": [0.8, 0.6, 0.9, 0.6, 0.8, 1.0, 0.0, 0.6, 1.0, 0.6, 0.9,
                                                              0.6]},
                "equipment": {
                    "schedule_equipment": [0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.4, 0.6, 0.8, 1.0, 0.8, 0.2, 0.6, 1.0,
                                           0.8, 0.8, 0.4, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1]},
                "lighting": {"illuminance": 500},
                "daylight": {"presence_type": "NP", "simultaneity_factor": 1.0},
                "water": {"dhw_demand_per_unit_l_d": 1.5},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 4.0},
                                             "ventilation": {"fan_power": 0.340}}),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 2.0},
                                           "ventilation": {"fan_power": 0.223}}),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 10.0},
                                             "ventilation": {"fan_power": 0.550}}),
        }
    },
    "5.01 Food Retail": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 20.0, "room_depth": 20.0, "room_height": 4.0, "external_walls": 4.0,
                               "glass_percentage": 0.0},
                "building_physics": {"heat_storage_capacity": 100},
                "climate": {"design_temperature": {"cooling_case": 26.0, "heating_case": 20}},
                "people": {"area_per_person": 8.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.2, 0.2, 0.4, 0.4, 0.4, 1.0, 1.0, 0.6,
                                                  0.4, 0.4, 0.6, 1.0, 1.0, 0.6, 0.4, 0.2, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 1},
                "equipment": {
                    "schedule_equipment": [0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0,
                                           1.0, 1.0, 1.0, 1.0, 1.0, 0.2, 0.2, 0.2, 0.2]},
                "lighting": {"illuminance": 300, "evaluation_plane": 0.05, "correction_factor_k0": 2.5},
                "daylight": {"presence_type": "DP", "simultaneity_factor": 1.0},
                "water": {"dhw_demand_per_unit_l_d": 1.5},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'], {
                "equipment": {"electrical_power_equipment": 2.0, "process_systems_power": 100.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'], {
                "equipment": {"electrical_power_equipment": 1.0, "process_systems_power": 80.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'], {
                "equipment": {"electrical_power_equipment": 3.0, "process_systems_power": 120.0}, }),
        }
    },
    "5.02 Specialty Store": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 20.0, "room_depth": 20.0, "room_height": 4.0, "external_walls": 4.0,
                               "glass_percentage": 0.0},
                "building_physics": {"heat_storage_capacity": 100},
                "climate": {"design_temperature": {"cooling_case": 26.0, "heating_case": 20}},
                "people": {"area_per_person": 8.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.2, 0.2, 0.4, 0.4, 0.4, 1.0, 1.0, 0.6,
                                                  0.4, 0.4, 0.6, 1.0, 1.0, 0.6, 0.4, 0.2, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 1},
                "equipment": {
                    "schedule_equipment": [0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0,
                                           1.0, 1.0, 1.0, 1.0, 1.0, 0.1, 0.1, 0.1, 0.1]},
                "lighting": {"illuminance": 300, "evaluation_plane": 0.05, "correction_factor_k0": 2.5},
                "daylight": {"presence_type": "DP", "simultaneity_factor": 1.0},
                "water": {"dhw_demand_per_unit_l_d": 1.5},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 2.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 1.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 3.0}, }),
        }
    },
    "5.03 Retail (Furniture, DIY, Garden)": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 20.0, "room_depth": 20.0, "room_height": 4.0, "external_walls": 4.0,
                               "glass_percentage": 0.0},
                "building_physics": {"heat_storage_capacity": 100},
                "climate": {"design_temperature": {"cooling_case": 26.0, "heating_case": 20}},
                "people": {"area_per_person": 15.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.2, 0.2, 0.4, 0.4, 0.4, 1.0, 1.0, 0.6,
                                                  0.4, 0.4, 0.6, 1.0, 1.0, 0.6, 0.4, 0.2, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 1},
                "equipment": {
                    "schedule_equipment": [0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0,
                                           1.0, 1.0, 1.0, 1.0, 0.1, 0.1, 0.1, 0.1, 0.1]},
                "lighting": {"illuminance": 300, "evaluation_plane": 0.05, "correction_factor_k0": 2.0},
                "daylight": {"presence_type": "DP", "simultaneity_factor": 1.0},
                "water": {"dhw_demand_per_unit_l_d": 1.5},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 2.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 1.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 3.0}, }),
        }
    },
    "6.01 Restaurant": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 12.0, "room_depth": 12.0, "room_height": 3.0, "external_walls": 4.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 101},
                "climate": {"relative_humidity": {"cooling_case": 70, "heating_case": 30}},
                "people": {"area_per_person": 2.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.2, 0.2, 0.2, 0.6, 1.0, 0.6,
                                                  0.0, 0.0, 0.0, 0.0, 0.2, 0.2, 0.6, 1.0, 0.2, 0.2]},
                "calendar": {"days_off_per_week": 1},
                "equipment": {
                    "schedule_equipment": [0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.4, 0.4, 0.4, 0.6, 1.0, 1.0, 0.1,
                                           0.1, 0.1, 0.1, 0.4, 0.4, 0.6, 1.0, 0.8, 0.4]},
                "lighting": {"illuminance": 200, "correction_factor_k0": 1.5},
                "daylight": {"presence_type": "NP", "simultaneity_factor": 1.0},
                "water": {"reference_unit": "Seat", "dhw_demand_per_unit_l_d": 15.0, "water_to_dhw_ratio": 3.0,},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 2.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 1.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 3.0}, }),
        }
    },
    "6.02 Self-Service Restaurant": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 20.0, "room_depth": 20.0, "room_height": 3.0, "external_walls": 4.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 93},
                "climate": {"relative_humidity": {"cooling_case": 70, "heating_case": 30}},
                "people": {"area_per_person": 2.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.4, 0.2, 0.4, 1.0, 0.4, 0.2,
                                                  0.4, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 1},
                "equipment": {
                    "schedule_equipment": [0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.4, 0.4, 0.4, 0.6, 1.0, 1.0, 0.8, 0.4,
                                           0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1]},
                "lighting": {"illuminance": 200, "correction_factor_k0": 1.5},
                "daylight": {"presence_type": "NP", "simultaneity_factor": 1.0},
                "water": {"reference_unit": "Seat", "dhw_demand_per_unit_l_d": 15.0, "water_to_dhw_ratio": 3.0,},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 2.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 1.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 3.0}, }),
        }
    },
    "6.03 Kitchen for Restaurant": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 6.0, "room_depth": 6.0, "room_height": 3.0, "external_walls": 3.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 116},
                "climate": {"design_temperature": {"cooling_case": 28.0, "heating_case": 20},
                            "relative_humidity": {"cooling_case": 100, "heating_case": 0}},
                "people": {"area_per_person": 5.0, "activity_level": 2.0, "moisture_production_non_person": 10.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.4, 0.6, 0.8, 1.0, 1.0, 0.6,
                                                  0.4, 0.0, 0.0, 0.4, 0.8, 1.0, 1.0, 0.4, 0.2, 0.0]},
                "calendar": {"days_off_per_week": 1},
                "equipment": {
                    "schedule_equipment": [0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.4, 0.6, 0.8, 1.0, 1.0, 0.6, 0.4,
                                           0.1, 0.1, 0.4, 0.8, 1.0, 1.0, 0.4, 0.2, 0.1]},
                "lighting": {"illuminance": 500},
                "daylight": {"presence_type": "DP", "simultaneity_factor": 1.0},
                "ventilation": {"process_related_outdoor_air_flow": 80.0},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'], {
                "equipment": {"electrical_power_equipment": 10.0, "process_systems_power": 190.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'], {
                "equipment": {"electrical_power_equipment": 10.0, "process_systems_power": 140.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'], {
                "equipment": {"electrical_power_equipment": 20.0, "process_systems_power": 230.0}, }),
        }
    },
    "6.04 Kitchen for Self-Service": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 12.0, "room_depth": 12.0, "room_height": 3.0, "external_walls": 3.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 99},
                "climate": {"design_temperature": {"cooling_case": 28.0, "heating_case": 20},
                            "relative_humidity": {"cooling_case": 100, "heating_case": 0}},
                "people": {"area_per_person": 5.0, "activity_level": 2.0, "moisture_production_non_person": 10.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.4, 0.4, 0.8, 1.0, 1.0, 0.6, 0.4,
                                                  0.2, 0.2, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 1},
                "equipment": {
                    "schedule_equipment": [0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.4, 0.4, 0.8, 1.0, 1.0, 0.6, 0.4, 0.2,
                                           0.2, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1]},
                "lighting": {"illuminance": 500},
                "daylight": {"presence_type": "DP", "simultaneity_factor": 1.0},
                "ventilation": {"process_related_outdoor_air_flow": 80.0},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'], {
                "equipment": {"electrical_power_equipment": 10.0, "process_systems_power": 190.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'], {
                "equipment": {"electrical_power_equipment": 10.0, "process_systems_power": 140.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'], {
                "equipment": {"electrical_power_equipment": 20.0, "process_systems_power": 230.0}, }),
        }
    },
    "7.01 Performance Hall": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 20.0, "room_depth": 20.0, "room_height": 7.0, "external_walls": 3.0,
                               "glass_percentage": 0},
                "building_physics": {"heat_storage_capacity": 111},
                "climate": {},
                "people": {"area_per_person": 3.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.2, 0.6,
                                                  0.6, 0.6, 0.6, 0.6, 0.6, 1.0, 1.0, 1.0, 0.6, 0.2]},
                "calendar": {"days_off_per_week": 1},
                "equipment": {
                    "schedule_equipment": [0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.2, 0.6, 0.6,
                                           0.6, 0.6, 0.6, 0.6, 1.0, 1.0, 1.0, 0.6, 0.2]},
                "lighting": {"illuminance": 300},
                "daylight": {"presence_type": "DP", "simultaneity_factor": 1.0},
                "water": {"dhw_demand_per_unit_l_d": 1.5},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 2.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 1.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 3.0}, }),
        }
    },
    "7.02 Multipurpose Hall": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 20.0, "room_depth": 20.0, "room_height": 7.0, "external_walls": 3.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 106},
                "climate": {},
                "people": {"area_per_person": 3.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.2, 0.6, 1.0, 1.0, 0.2, 0.2, 1.0,
                                                  1.0, 0.6, 0.6, 0.6, 0.6, 1.0, 1.0, 0.6, 0.2, 0.0]},
                "calendar": {"days_off_per_week": 1},
                "equipment": {
                    "schedule_equipment": [0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.2, 0.6, 1.0, 1.0, 0.2, 0.2, 1.0, 1.0,
                                           0.6, 0.6, 0.6, 0.6, 1.0, 1.0, 0.6, 0.2, 0.1]},
                "lighting": {"illuminance": 300},
                "daylight": {"presence_type": "DP", "simultaneity_factor": 1.0},
                "water": {"dhw_demand_per_unit_l_d": 1.5},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 4.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 2.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 6.0}, }),
        }
    },
    "7.03 Exhibition Hall": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 20.0, "room_depth": 20.0, "room_height": 7.0, "external_walls": 3.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 106},
                "climate": {},
                "people": {"area_per_person": 3.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.2, 0.6, 1.0, 1.0, 0.2, 0.2, 1.0,
                                                  1.0, 0.6, 0.6, 0.6, 0.6, 1.0, 1.0, 0.6, 0.2, 0.0]},
                "calendar": {"days_off_per_week": 1},
                "equipment": {
                    "schedule_equipment": [0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.2, 0.6, 1.0, 1.0, 0.2, 0.2, 1.0, 1.0,
                                           0.6, 0.6, 0.6, 0.6, 1.0, 1.0, 0.6, 0.2, 0.1]},
                "lighting": {"illuminance": 600},
                "daylight": {"presence_type": "DP", "simultaneity_factor": 1.0},
                "water": {"dhw_demand_per_unit_l_d": 1.5},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 7.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 3.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 15.0}, }),
        }
    },
    "8.01 Hospital Ward Room": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 6.0, "room_depth": 6.0, "room_height": 2.5, "external_walls": 2.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 107},
                "climate": {"design_temperature": {"cooling_case": 26.0, "heating_case": 22.0}},
                "people": {"area_per_person": 15.0,
                           "schedule_occupancy": [1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0,
                                                  1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0]},
                "calendar": {"days_off_per_week": 0},
                "equipment": {
                    "schedule_equipment": [0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2,
                                           0.2, 0.2, 0.2, 0.2, 0.8, 0.6, 0.4, 0.2, 0.2]},
                "lighting": {"illuminance": 100, "correction_factor_k0": 3.0, "is_residential": True},
                "daylight": {"presence_type": "DP", "simultaneity_factor": 0.5},
                "water": {"reference_unit": "Bed", "dhw_demand_per_unit_l_d": 60, "water_to_dhw_ratio": 4.0,},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 6.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 4.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 8.0},
                                             "ventilation": {"airflow_control_strategy": "kein"}}),
        }
    },
    "8.02 Nurses' Station": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 6.0, "room_depth": 6.0, "room_height": 3.0, "external_walls": 1.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 107},
                "climate": {},
                "people": {"area_per_person": 3.0,
                           "schedule_occupancy": [0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.4, 1.0, 0.6, 0.6, 0.6, 0.6, 1.0, 0.6,
                                                  0.6, 0.6, 0.6, 1.0, 0.4, 0.2, 0.2, 0.2, 0.2, 0.2]},
                "calendar": {"days_off_per_week": 0},
                "equipment": {
                    "schedule_equipment": [0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.4, 1.0, 0.6, 0.6, 0.6, 0.6, 1.0, 0.6, 0.6,
                                           0.6, 0.6, 1.0, 0.4, 0.2, 0.2, 0.2, 0.2, 0.2]},
                "lighting": {"illuminance": 500},
                "daylight": {"presence_type": "DP", "simultaneity_factor": 1.0},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 10.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 5.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 15.0},
                                             "ventilation": {"airflow_control_strategy": "kein"}}),
        }
    },
    "8.03 Treatment Room": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 6.0, "room_depth": 6.0, "room_height": 3.0, "external_walls": 2.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 112},
                "climate": {"design_temperature": {"cooling_case": 26.0, "heating_case": 22.0}},
                "people": {"area_per_person": 5.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.2, 0.6, 1.0, 1.0, 0.8, 0.4, 0.6,
                                                  1.0, 0.8, 0.6, 0.2, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 1},
                "equipment": {
                    "schedule_equipment": [0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.2, 0.6, 0.8, 1.0, 0.8, 0.4, 0.6, 1.0,
                                           0.8, 0.6, 0.2, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1]},
                "lighting": {"illuminance": 500, "correction_factor_k0": 1.5},
                "daylight": {"presence_type": "DP", "simultaneity_factor": 1.0},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'], {
                "equipment": {"electrical_power_equipment": 15.0, "process_systems_power": 15.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'], {
                "equipment": {"electrical_power_equipment": 10.0, "process_systems_power": 5.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'], {
                "equipment": {"electrical_power_equipment": 20.0, "process_systems_power": 20.0},
                "ventilation": {"airflow_control_strategy": "kein"}}),
        }
    },
    "9.01 Production (Heavy Work)": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 20.0, "room_depth": 20.0, "room_height": 7.0, "external_walls": 3.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 106},
                "climate": {"design_temperature": {"cooling_case": 30.0, "heating_case": 18},
                            "relative_humidity": {"cooling_case": 70, "heating_case": 30}},
                "people": {"area_per_person": 15.0, "activity_level": 2.0, "moisture_production_non_person": 0.0,
                           "schedule_occupancy": [0.2, 0.2, 0.2, 0.2, 0.2, 0.5, 0.8, 1.0, 1.0, 0.8, 1.0, 0.5, 0.8, 1.0,
                                                  1.0, 0.8, 0.8, 0.8, 0.5, 0.5, 0.5, 0.5, 0.2, 0.2]},
                "calendar": {"days_off_per_week": 2},
                "equipment": {
                    "schedule_equipment": [0.2, 0.2, 0.2, 0.2, 0.2, 0.5, 0.8, 1.0, 1.0, 0.8, 1.0, 0.5, 0.8, 1.0, 1.0,
                                           0.8, 0.8, 0.8, 0.5, 0.5, 0.5, 0.5, 0.2, 0.2]},
                "lighting": {"illuminance": 300},
                "daylight": {"presence_type": "NP", "simultaneity_factor": 1.0},
                "ventilation": {"process_related_outdoor_air_flow": 10.0},
                "water": {"dhw_demand_per_unit_l_d": 3.0},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'], {
                "equipment": {"electrical_power_equipment": 5.0, "process_systems_power": 15.0},
                "lighting": {"lamp_luminous_efficacy": 130.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'], {
                "equipment": {"electrical_power_equipment": 5.0, "process_systems_power": 10.0},
                "lighting": {"lamp_luminous_efficacy": 160.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'], {
                "equipment": {"electrical_power_equipment": 10.0, "process_systems_power": 30.0},
                "lighting": {"lamp_luminous_efficacy": 70.0}, }),
        }
    },
    "9.02 Production (Light Work)": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 20.0, "room_depth": 20.0, "room_height": 7.0, "external_walls": 3.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 106},
                "climate": {"relative_humidity": {"cooling_case": 70, "heating_case": 30}},
                "people": {"area_per_person": 15.0, "moisture_production_non_person": 0.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.2, 0.6, 1.0, 1.0, 0.8, 0.4, 0.6,
                                                  1.0, 0.8, 0.6, 0.2, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 2},
                "equipment": {
                    "schedule_equipment": [0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.6, 1.0, 1.0, 0.8, 0.4, 0.6, 1.0,
                                           0.8, 0.6, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2]},
                "lighting": {"illuminance": 500},
                "daylight": {"presence_type": "NP", "simultaneity_factor": 1.0},
                "ventilation": {"process_related_outdoor_air_flow": 5.0},
                "water": {"dhw_demand_per_unit_l_d": 3.0},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'], {
                "equipment": {"electrical_power_equipment": 5.0, "process_systems_power": 10.0},
                "lighting": {"lamp_luminous_efficacy": 130.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'], {
                "equipment": {"electrical_power_equipment": 5.0, "process_systems_power": 5.0},
                "lighting": {"lamp_luminous_efficacy": 160.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'], {
                "equipment": {"electrical_power_equipment": 10.0, "process_systems_power": 20.0},
                "lighting": {"lamp_luminous_efficacy": 70.0}, }),
        }
    },
    "9.03 Laboratory": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 10.0, "room_depth": 7.0, "room_height": 4.0, "external_walls": 3.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 115},
                "climate": {},
                "people": {"area_per_person": 15.0, "moisture_production_non_person": 0.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.2, 0.6, 1.0, 1.0, 0.8, 0.4, 0.6,
                                                  1.0, 0.8, 0.6, 0.2, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 2},
                "equipment": {
                    "schedule_equipment": [0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.6, 1.0, 1.0, 0.8, 0.4, 0.6, 1.0,
                                           0.8, 0.6, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2]},
                "lighting": {"illuminance": 500},
                "daylight": {"presence_type": "DP", "simultaneity_factor": 1.0},
                "ventilation": {"process_related_outdoor_air_flow": 12.0},
                "water": {"dhw_demand_per_unit_l_d": 3.0},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'], {
                "equipment": {"electrical_power_equipment": 5.0, "process_systems_power": 15.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'], {
                "equipment": {"electrical_power_equipment": 5.0, "process_systems_power": 10.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'], {
                "equipment": {"electrical_power_equipment": 10.0, "process_systems_power": 30.0}, }),
        }
    },
    "10.01 Warehouse": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 20.0, "room_depth": 20.0, "room_height": 7.0, "external_walls": 3.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 106},
                "climate": {"design_temperature": {"cooling_case": 30.0, "heating_case": 18},
                            "relative_humidity": {"cooling_case": 70, "heating_case": 30}},
                "people": {"area_per_person": 10.0, "activity_level": 2.0, "moisture_production_non_person": 0.0,
                           "schedule_occupancy": [0.2, 0.2, 0.2, 0.2, 0.2, 0.5, 0.8, 1.0, 1.0, 0.8, 1.0, 0.5, 0.8, 1.0,
                                                  1.0, 0.8, 0.8, 0.8, 0.5, 0.5, 0.5, 0.5, 0.2, 0.2]},
                "calendar": {"days_off_per_week": 2},
                "equipment": {
                    "schedule_equipment": [0.2, 0.2, 0.2, 0.2, 0.2, 0.5, 0.8, 1.0, 1.0, 0.8, 1.0, 0.5, 0.8, 1.0, 1.0,
                                           0.8, 0.8, 0.8, 0.5, 0.5, 0.5, 0.5, 0.2, 0.2]},
                "lighting": {"illuminance": 200, "evaluation_plane": 0.05, "correction_factor_k0": 1.5},
                "daylight": {"presence_type": "NP", "simultaneity_factor": 1.0},
                "water": {"dhw_demand_per_unit_l_d": 3.0},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 2.0},
                                             "lighting": {"lamp_luminous_efficacy": 130.0},
                                             "ventilation": {"fan_power": 0.340}}),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 1.0},
                                           "lighting": {"lamp_luminous_efficacy": 160.0},
                                           "ventilation": {"fan_power": 0.223}}),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 3.0},
                                             "lighting": {"lamp_luminous_efficacy": 70.0},
                                             "ventilation": {"airflow_control_strategy": "kein", "fan_power": 0.550}}),
        }
    },
    "11.01 Gymnasium": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 30.0, "room_depth": 20.0, "room_height": 7.0, "external_walls": 3.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 101},
                "climate": {"design_temperature": {"cooling_case": 26.0, "heating_case": 18},
                            "relative_humidity": {"cooling_case": 70, "heating_case": 30}},
                "people": {"area_per_person": 20.0, "activity_level": 3.0,
                           "clothing": {"cooling_case": 0.3, "heating_case": 0.3},
                           "moisture_production_non_person": 0.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.5, 0.8, 1.0, 1.0, 0.8, 0.0, 0.8,
                                                  1.0, 1.0, 0.8, 0.5, 0.8, 0.8, 0.8, 0.5, 0.5, 0.0]},
                "calendar": {"days_off_per_week": 2,
                             "monthly_simultaneous_profile": [0.8, 0.6, 0.9, 0.6, 0.8, 1.0, 0.0, 0.6, 1.0, 0.6, 0.9,
                                                              0.6]},
                "equipment": {
                    "schedule_equipment": [0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.5, 0.8, 1.0, 1.0, 0.8, 0.8, 0.8, 1.0,
                                           1.0, 0.8, 0.5, 0.8, 0.8, 0.8, 0.5, 0.5, 0.1]},
                "lighting": {"illuminance": 300, "evaluation_plane": 0.05, "correction_factor_k0": 1.67},
                "daylight": {"presence_type": "NP", "simultaneity_factor": 1.0},
                "water": {"reference_unit": "Shower", "dhw_demand_per_unit_l_d": 20.0, "units_per_person": 6.0, "water_to_dhw_ratio": 3.0,},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 1.0},
                                             "ventilation": {"fan_power": 0.340}}),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 0.0},
                                           "ventilation": {"fan_power": 0.223}}),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 2.0},
                                             "ventilation": {"airflow_control_strategy": "kein", "fan_power": 0.550}}),
        }
    },
    "11.02 Fitness Room": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 12.0, "room_depth": 12.0, "room_height": 3.0, "external_walls": 3.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 99},
                "climate": {"design_temperature": {"cooling_case": 26.0, "heating_case": 18},
                            "relative_humidity": {"cooling_case": 70, "heating_case": 30}},
                "people": {"area_per_person": 10.0, "activity_level": 3.0,
                           "clothing": {"cooling_case": 0.3, "heating_case": 0.3},
                           "moisture_production_non_person": 0.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.5, 0.8, 1.0, 1.0, 0.8, 0.0, 0.8,
                                                  1.0, 1.0, 0.8, 0.5, 0.8, 0.8, 0.8, 0.5, 0.5, 0.0]},
                "calendar": {"days_off_per_week": 1},
                "equipment": {
                    "schedule_equipment": [0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.5, 0.8, 1.0, 1.0, 0.8, 0.8, 0.8, 1.0,
                                           1.0, 0.8, 0.5, 0.8, 0.8, 0.8, 0.5, 0.5, 0.1]},
                "lighting": {"illuminance": 300, "evaluation_plane": 0.05},
                "daylight": {"presence_type": "NP", "simultaneity_factor": 1.0},
                "water": {"reference_unit": "Shower", "dhw_demand_per_unit_l_d": 20.0, "units_per_person": 3.0, "water_to_dhw_ratio": 3.0,},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 2.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 1.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 3.0}, }),
        }
    },
    "11.03 Swimming Hall": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 20.0, "room_depth": 20.0, "room_height": 7.0, "external_walls": 3.0,
                               "glass_percentage": 50},
                "building_physics": {"heat_storage_capacity": 106},
                "climate": {"design_temperature": {"cooling_case": 34.0, "heating_case": 24},
                            "relative_humidity": {"cooling_case": 65.0, "heating_case": 55.0}},
                "people": {"area_per_person": 10.0, "activity_level": 2.0,
                           "clothing": {"cooling_case": 0.1, "heating_case": 0.1},
                           "moisture_production_non_person": 10.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.5, 0.8, 1.0, 1.0, 0.8, 0.0, 0.8,
                                                  1.0, 1.0, 0.8, 0.5, 0.8, 0.8, 0.8, 0.5, 0.5, 0.0]},
                "calendar": {"days_off_per_week": 1},
                "equipment": {
                    "schedule_equipment": [0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.5, 0.8, 1.0, 1.0, 0.8, 0.8, 0.8, 1.0,
                                           1.0, 0.8, 0.5, 0.8, 0.8, 0.8, 0.5, 0.5, 0.1]},
                "lighting": {"illuminance": 300, "evaluation_plane": 0.05},
                "daylight": {"presence_type": "NP", "simultaneity_factor": 1.0},
                "ventilation": {"process_related_outdoor_air_flow": 20.0},
                "water": {"reference_unit": "Shower", "dhw_demand_per_unit_l_d": 20.0, "units_per_person": 5.0, "water_to_dhw_ratio": 3.0,},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'], {
                "equipment": {"electrical_power_equipment": 3.0, "process_systems_power": 100.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'], {
                "equipment": {"electrical_power_equipment": 2.0, "process_systems_power": 50.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'], {
                "equipment": {"electrical_power_equipment": 4.0, "process_systems_power": 150.0}, }),
        }
    },
    "12.01 Circulation Area": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 10.0, "room_depth": 2.0, "room_height": 2.5, "external_walls": 1.0,
                               "glass_percentage": 30.0},
                "building_physics": {"heat_storage_capacity": 126},
                "climate": {"relative_humidity": {"cooling_case": 100, "heating_case": 0}},
                "people": {"area_per_person": 0.0, "moisture_production_non_person": 0.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.2, 0.4, 0.4, 0.4, 0.4, 0.4, 0.4, 0.4,
                                                  0.4, 0.4, 0.4, 0.4, 0.2, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 0},
                "equipment": {
                    "schedule_equipment": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0,
                                           0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "lighting": {"illuminance": 100, "evaluation_plane": 0.05},
                "daylight": {"presence_type": "SP", "simultaneity_factor": 0.5},
                "ventilation": {"ventilation_rate_non_person": 0.5},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 0.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 0.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 0.0},
                                             "ventilation": {"airflow_control_strategy": "kein"}}),
        }
    },
    "12.02 Circulation Area 24h": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 10.0, "room_depth": 2.0, "room_height": 2.5, "external_walls": 1.0,
                               "glass_percentage": 30.0},
                "building_physics": {"heat_storage_capacity": 126},
                "climate": {"relative_humidity": {"cooling_case": 100, "heating_case": 0}},
                "people": {"area_per_person": 0.0, "moisture_production_non_person": 0.0,
                           "schedule_occupancy": [0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.4, 0.4, 0.4, 0.4, 0.4, 0.4, 0.4,
                                                  0.4, 0.4, 0.4, 0.4, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2]},
                "calendar": {"days_off_per_week": 0},
                "equipment": {
                    "schedule_equipment": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0,
                                           0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "lighting": {"illuminance": 200, "evaluation_plane": 0.05},
                "daylight": {"presence_type": "SP", "simultaneity_factor": 0.5},
                "ventilation": {"ventilation_rate_non_person": 0.5},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 0.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 0.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 0.0},
                                             "ventilation": {"airflow_control_strategy": "kein"}}),
        }
    },
    "12.03 Stairwell": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 10.0, "room_depth": 2.0, "room_height": 2.5, "external_walls": 1.0,
                               "glass_percentage": 30.0},
                "building_physics": {"heat_storage_capacity": 126},
                "climate": {"design_temperature": {"cooling_case": 26.0, "heating_case": 18},
                            "relative_humidity": {"cooling_case": 100, "heating_case": 0}},
                "people": {"area_per_person": 0.0, "moisture_production_non_person": 0.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.2, 0.4, 0.4, 0.4, 0.4, 0.4, 0.4, 0.4,
                                                  0.4, 0.4, 0.4, 0.4, 0.2, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 0},
                "equipment": {
                    "schedule_equipment": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0,
                                           0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "lighting": {"illuminance": 100, "evaluation_plane": 0.05},
                "daylight": {"presence_type": "SP", "simultaneity_factor": 0.5},
                "ventilation": {"ventilation_rate_non_person": 0.5},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 0.0},
                                             "ventilation": {"airflow_control_strategy": "kein"}}),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 0.0},
                                           "ventilation": {"airflow_control_strategy": "kein"}}),
            # 'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'], {"equipment": {"electrical_power_equipment": 0.0}, "ventilation": {"airflow_control_strategy": "kein"}}),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 0.0},
                                             "ventilation": {"airflow_control_strategy": "kein", "fan_power": 0.0,
                                                             "heat_recovery_efficiency": 0.0,
                                                             "heat_recovery_system_efficiency": 0.0, }}),
        }
    },
    "12.04 Ancillary Room": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 5.0, "room_depth": 4.0, "room_height": 2.5, "external_walls": 1.0,
                               "glass_percentage": 30.0},
                "building_physics": {"heat_storage_capacity": 114},
                "climate": {"design_temperature": {"cooling_case": 26.0, "heating_case": 18},
                            "relative_humidity": {"cooling_case": 100, "heating_case": 0}},
                "people": {"area_per_person": 0.0, "moisture_production_non_person": 0.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.2, 0.4, 0.4, 0.4, 0.4, 0.4, 0.4, 0.4,
                                                  0.4, 0.4, 0.4, 0.4, 0.2, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 0},
                "equipment": {
                    "schedule_equipment": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0,
                                           0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "lighting": {"illuminance": 100, "evaluation_plane": 0.05},
                "daylight": {"presence_type": "SP", "simultaneity_factor": 0.5},
                "ventilation": {"ventilation_rate_non_person": 0.5},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 0.0},
                                             "ventilation": {"fan_power": 0.280}}),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 0.0},
                                           "ventilation": {"fan_power": 0.166}}),
            # 'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'], {"equipment": {"electrical_power_equipment": 0.0}, "ventilation": {"airflow_control_strategy": "kein", "fan_power": 0.400}}),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 0.0},
                                             "ventilation": {"airflow_control_strategy": "kein", "fan_power": 0.0,
                                                             "heat_recovery_efficiency": 0.0,
                                                             "heat_recovery_system_efficiency": 0.0, }}),
        }
    },
    "12.05 Kitchen, Tea Kitchen": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 5.0, "room_depth": 4.0, "room_height": 2.5, "external_walls": 1.0,
                               "glass_percentage": 30.0},
                "building_physics": {"heat_storage_capacity": 114},
                "climate": {"relative_humidity": {"cooling_case": 100, "heating_case": 0}},
                "people": {"area_per_person": 2.0, "moisture_production_non_person": 10.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.2, 0.2, 0.2, 0.4, 0.8, 1.0, 0.8,
                                                  0.4, 0.2, 0.2, 0.2, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 2},
                "equipment": {
                    "schedule_equipment": [0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.2, 0.2, 0.2, 0.4, 0.8, 1.0, 0.8, 0.4,
                                           0.2, 0.2, 0.2, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1]},
                "lighting": {"illuminance": 200},
                "daylight": {"presence_type": "SP", "simultaneity_factor": 0.5},
                "ventilation": {"process_related_outdoor_air_flow": 10.0},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 40.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 30.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 50.0}, }),
        }
    },
    "12.06 WC, Bathroom, Shower": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 5.0, "room_depth": 4.0, "room_height": 2.5, "external_walls": 1.0,
                               "glass_percentage": 30.0},
                "building_physics": {"heat_storage_capacity": 114},
                "climate": {"relative_humidity": {"cooling_case": 100, "heating_case": 0}},
                "people": {"area_per_person": 0.0, "moisture_production_non_person": 10.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.2, 0.4, 0.6, 0.8, 0.8, 0.4, 0.6,
                                                  0.8, 0.8, 0.4, 0.2, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 2},
                "equipment": {
                    "schedule_equipment": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0,
                                           0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "lighting": {"illuminance": 200, "evaluation_plane": 0.05},
                "daylight": {"presence_type": "SP", "simultaneity_factor": 0.5},
                "ventilation": {"ventilation_rate_non_person": 8.0},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 0.0},
                                             "ventilation": {"fan_power": 0.280}}),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 0.0},
                                           "ventilation": {"fan_power": 0.166}}),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 0.0},
                                             "ventilation": {"fan_power": 0.400}}),
        }
    },
    "12.07 WC": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 2.0, "room_depth": 2.0, "room_height": 2.5, "external_walls": 1.0,
                               "glass_percentage": 30.0},
                "building_physics": {"heat_storage_capacity": 155},
                "climate": {"relative_humidity": {"cooling_case": 100, "heating_case": 0}},
                "people": {"area_per_person": 0.0, "moisture_production_non_person": 1.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.2, 0.4, 0.6, 0.8, 0.8, 0.4, 0.6,
                                                  0.8, 0.8, 0.4, 0.2, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 2},
                "equipment": {
                    "schedule_equipment": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0,
                                           0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "lighting": {"illuminance": 200, "evaluation_plane": 0.05},
                "daylight": {"presence_type": "SP", "simultaneity_factor": 0.5},
                "ventilation": {"ventilation_rate_non_person": 8.0},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 0.0},
                                             "ventilation": {"fan_power": 0.280}}),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 0.0},
                                           "ventilation": {"fan_power": 0.166}}),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 0.0},
                                             "ventilation": {"fan_power": 0.400}}),
        }
    },
    "12.08 Changing Room, Shower": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 6.0, "room_depth": 6.0, "room_height": 3.0, "external_walls": 1.0,
                               "glass_percentage": 30.0},
                "building_physics": {"heat_storage_capacity": 111},
                "climate": {"relative_humidity": {"cooling_case": 100, "heating_case": 0}},
                "people": {"area_per_person": 0.0, "clothing": {"cooling_case": 0.1, "heating_case": 0.1},
                           "moisture_production_non_person": 0.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.2, 0.4, 0.6, 0.8, 0.8, 0.4, 0.6,
                                                  0.8, 0.8, 0.4, 0.2, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 1},
                "equipment": {
                    "schedule_equipment": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0,
                                           0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "lighting": {"illuminance": 200, "evaluation_plane": 0.05},
                "daylight": {"presence_type": "SP", "simultaneity_factor": 0.5},
                "ventilation": {"process_related_outdoor_air_flow": 8.0},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 0.0},
                                             "ventilation": {"fan_power": 0.280}}),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 0.0},
                                           "ventilation": {"fan_power": 0.166}}),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 0.0},
                                             "ventilation": {"airflow_control_strategy": "kein", "fan_power": 0.400}}),
        }
    },
    "12.09 Parking Garage": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 20.0, "room_depth": 20.0, "room_height": 3.0, "external_walls": 0.0,
                               "glass_percentage": 0.0},
                "building_physics": {"heat_storage_capacity": 90},
                "climate": {"design_temperature": {"cooling_case": 26.0, "heating_case": 0},
                            "relative_humidity": {"cooling_case": 100, "heating_case": 0}},
                "people": {"area_per_person": 0.0, "moisture_production_non_person": 0.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.2, 0.4, 0.6, 0.8, 0.8, 0.4, 0.6,
                                                  0.8, 0.8, 0.4, 0.2, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 0},
                "equipment": {
                    "schedule_equipment": [0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.2, 0.4, 0.6, 0.8, 0.8, 0.4, 0.6, 0.8,
                                           0.8, 0.4, 0.2, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1]},
                "lighting": {"illuminance": 75, "evaluation_plane": 0.05},
                "daylight": {"presence_type": "SP", "simultaneity_factor": 0.5},
                "ventilation": {"process_related_outdoor_air_flow": 2.0},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 1.0},
                                             "lighting": {"lamp_luminous_efficacy": 130.0},
                                             "ventilation": {"fan_power": 0.140}}),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 0.0},
                                           "lighting": {"lamp_luminous_efficacy": 160.0},
                                           "ventilation": {"fan_power": 0.083}}),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 2.0},
                                             "lighting": {"lamp_luminous_efficacy": 70.0},
                                             "ventilation": {"fan_power": 0.140}}),
        }
    },
    "12.10 Laundry Room": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 6.0, "room_depth": 6.0, "room_height": 3.0, "external_walls": 1.0,
                               "glass_percentage": 30.0},
                "building_physics": {"heat_storage_capacity": 111},
                "climate": {"design_temperature": {"cooling_case": 26.0, "heating_case": 18},
                            "relative_humidity": {"cooling_case": 100, "heating_case": 0}},
                "people": {"area_per_person": 0.0, "moisture_production_non_person": 40.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.2, 0.4, 0.6, 0.8, 0.8, 0.4, 0.6,
                                                  0.8, 0.8, 0.4, 0.2, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 0},
                "equipment": {
                    "schedule_equipment": [0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.2, 0.4, 0.6, 0.8, 0.8, 0.4, 0.6, 0.8,
                                           0.8, 0.4, 0.2, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1]},
                "lighting": {"illuminance": 300, "evaluation_plane": 0.05},
                "daylight": {"presence_type": "SP", "simultaneity_factor": 0.5},
                "ventilation": {"ventilation_rate_non_person": 4.0},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'],
                                            {"equipment": {"electrical_power_equipment": 20.0},
                                             "ventilation": {"fan_power": 0.280}}),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'],
                                          {"equipment": {"electrical_power_equipment": 15.0},
                                           "ventilation": {"fan_power": 0.166}}),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'],
                                            {"equipment": {"electrical_power_equipment": 25.0},
                                             "ventilation": {"airflow_control_strategy": "kein", "fan_power": 0.400}}),
        }
    },
    "12.11 Cold Storage Room": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 6.0, "room_depth": 6.0, "room_height": 3.0, "external_walls": 1.0,
                               "glass_percentage": 0.0},
                "building_physics": {"heat_storage_capacity": 111},
                "climate": {"design_temperature": {"cooling_case": 26.0, "heating_case": 0},
                            "relative_humidity": {"cooling_case": 100, "heating_case": 0}},
                "people": {"area_per_person": 0.0, "clothing": {"cooling_case": 3.0, "heating_case": 3.0},
                           "moisture_production_non_person": 0.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0,
                                                  0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 2},
                "equipment": {
                    "schedule_equipment": [0.4, 0.4, 0.4, 0.4, 0.4, 0.4, 0.4, 0.4, 0.4, 0.8, 1.0, 1.0, 0.6, 0.4, 0.4,
                                           0.4, 0.4, 0.4, 0.4, 0.4, 0.4, 0.4, 0.4, 0.4]},
                "lighting": {"illuminance": 100, "evaluation_plane": 0.05, "is_server_or_cooling": True},
                "daylight": {"presence_type": "SP", "simultaneity_factor": 0.5},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'], {
                "equipment": {"electrical_power_equipment": 0.0, "process_systems_power": 100.0},
                "ventilation": {"airflow_control_strategy": "kein"}}),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'], {
                "equipment": {"electrical_power_equipment": 0.0, "process_systems_power": 80.0},
                "ventilation": {"airflow_control_strategy": "kein"}}),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'], {
                "equipment": {"electrical_power_equipment": 0.0, "process_systems_power": 120.0},
                "ventilation": {"airflow_control_strategy": "kein"}}),
        }
    },
    "12.12 Server Room": {
        'base': create_zone_profile(
            _PROFILE_DEFAULTS['base'],
            {
                "dimensions": {"room_length": 5.0, "room_depth": 4.0, "room_height": 3.0, "external_walls": 1.0,
                               "glass_percentage": 0.0},
                "building_physics": {"heat_storage_capacity": 121},
                "climate": {"design_temperature": {"cooling_case": 26.0, "heating_case": 18}},
                "people": {"area_per_person": 0.0, "moisture_production_non_person": 0.0,
                           "schedule_occupancy": [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.2, 0.4, 0.6, 0.8, 0.8, 0.4, 0.6,
                                                  0.8, 0.8, 0.4, 0.2, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]},
                "calendar": {"days_off_per_week": 0},
                "equipment": {
                    "schedule_equipment": [1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0,
                                           1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0]},
                "lighting": {"illuminance": 200, "evaluation_plane": 0.05, "is_server_or_cooling": True},
                "daylight": {"presence_type": "SP", "simultaneity_factor": 0.5},
                "ventilation": {"ventilation_rate_non_person": 0.5},
            }
        ),
        'overrides': {
            'Standard': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Standard'], {
                "equipment": {"electrical_power_equipment": 0.0, "process_systems_power": 150.0}, }),
            'Target': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Target'], {
                "equipment": {"electrical_power_equipment": 0.0, "process_systems_power": 100.0}, }),
            'Existing': create_zone_profile(_PROFILE_DEFAULTS['overrides']['Existing'], {
                "equipment": {"electrical_power_equipment": 0.0, "process_systems_power": 200.0}, }),
        }
    },
}

BUILDINGS = {
    "I.1 MFH": {
        "1.01 Residential MFH": 85.0,
        "12.03 Stairwell": 10.0,
        "12.04 Ancillary Room": 5.0,
    },
    "I.2 Hotel": {
        "2.01 Hotel Room": 55.0,
        "2.02 Reception, Lobby": 5.0,
        "3.01 Office (Cellular, Group)": 5.0,
        "3.03 Meeting Room": 5.0,
        "12.01 Circulation Area": 10.0,
        "12.02 Circulation Area 24h": 5.0,
        "12.03 Stairwell": 5.0,
        "12.04 Ancillary Room": 5.0,
        "12.06 WC, Bathroom, Shower": 5.0,
    },
    "II Wohnen EFH": {
        "1.02 Residential SFH": 90.0,
        "12.04 Ancillary Room": 10.0,
    },
    "III Büro": {
        "3.01 Office (Cellular, Group)": 40.0,
        "3.02 Office (Open Plan)": 15.0,
        "3.03 Meeting Room": 5.0,
        "3.04 Counter Hall, Reception": 5.0,
        "12.01 Circulation Area": 20.0,
        "12.03 Stairwell": 5.0,
        "12.04 Ancillary Room": 5.0,
        "12.05 Kitchen, Tea Kitchen": 2.0,
        "12.07 WC": 2.0,
        "12.12 Server Room": 1.0,
    },
    "IV.1 Volksschule": {
        "3.01 Office (Cellular, Group)": 5.0,
        "4.01 Classroom": 45.0,
        "4.02 Staff Room": 4.0,
        "4.03 Library": 4.0,
        "4.05 Specialized Classroom": 5.0,
        "12.01 Circulation Area": 20.0,
        "12.03 Stairwell": 5.0,
        "12.04 Ancillary Room": 10.0,
        "12.07 WC": 2.0,
    },
    "IV.2 Hochschule": {
        "2.02 Reception, Lobby": 5.0,
        "3.01 Office (Cellular, Group)": 10.0,
        "3.03 Meeting Room": 5.0,
        "3.04 Counter Hall, Reception": 5.0,
        "4.01 Classroom": 10.0,
        "4.02 Staff Room": 5.0,
        "4.03 Library": 5.0,
        "4.04 Lecture Hall": 15.0,
        "4.05 Specialized Classroom": 5.0,
        "12.01 Circulation Area": 20.0,
        "12.03 Stairwell": 5.0,
        "12.04 Ancillary Room": 7.0,
        "12.07 WC": 2.0,
        "12.12 Server Room": 1.0,
    },
    "V.1 Lebensmittelgeschäft": {
        "3.01 Office (Cellular, Group)": 5.0,
        "5.01 Food Retail": 60.0,
        "12.01 Circulation Area": 20.0,
        "12.03 Stairwell": 5.0,
        "12.04 Ancillary Room": 5.0,
        "12.07 WC": 1.0,
        "12.08 Changing Room, Shower": 2.0,
        "12.11 Cold Storage Room": 2.0,
    },
    "V.2 Fachgeschäft": {
        "3.01 Office (Cellular, Group)": 5.0,
        "5.02 Specialty Store": 60.0,
        "12.01 Circulation Area": 20.0,
        "12.03 Stairwell": 5.0,
        "12.04 Ancillary Room": 7.0,
        "12.07 WC": 1.0,
        "12.08 Changing Room, Shower": 2.0,
    },
    "V.3 Verkauf Möbel, Bau, Garten": {
        "3.01 Office (Cellular, Group)": 5.0,
        "5.03 Retail (Furniture, DIY, Garden)": 60.0,
        "12.01 Circulation Area": 20.0,
        "12.03 Stairwell": 5.0,
        "12.04 Ancillary Room": 7.0,
        "12.07 WC": 1.0,
        "12.08 Changing Room, Shower": 2.0,
    },
    "VI Restaurant": {
        "3.01 Office (Cellular, Group)": 5.0,
        "6.01 Restaurant": 50.0,
        "6.03 Kitchen for Restaurant": 10.0,
        "12.01 Circulation Area": 20.0,
        "12.04 Ancillary Room": 10.0,
        "12.07 WC": 1.0,
        "12.08 Changing Room, Shower": 2.0,
        "12.11 Cold Storage Room": 2.0,
    },
    "VII Versammlungslokal": {
        "3.01 Office (Cellular, Group)": 5.0,
        "7.01 Performance Hall": 20.0,
        "7.02 Multipurpose Hall": 20.0,
        "7.03 Exhibition Hall": 20.0,
        "12.01 Circulation Area": 20.0,
        "12.04 Ancillary Room": 10.0,
        "12.07 WC": 5.0,
    },
    "VIII Spital": {
        "3.01 Office (Cellular, Group)": 5.0,
        "8.01 Hospital Ward Room": 40.0,
        "8.02 Nurses' Station": 5.0,
        "8.03 Treatment Room": 10.0,
        "12.01 Circulation Area": 10.0,
        "12.02 Circulation Area 24h": 10.0,
        "12.03 Stairwell": 5.0,
        "12.04 Ancillary Room": 10.0,
        "12.07 WC": 5.0,
    },
    "VIII.1 Spital": {
        "3.01 Office (Cellular, Group)": 5.0,
        "8.01 Hospital Ward Room": 35.0,
        "8.02 Nurses' Station": 5.0,
        "8.03 Treatment Room": 15.0,
        "12.01 Circulation Area": 10.0,
        "12.02 Circulation Area 24h": 10.0,
        "12.03 Stairwell": 5.0,
        "12.04 Ancillary Room": 10.0,
        "12.07 WC": 5.0,
    },
    "VIII.2 Pflege": {
        "3.01 Office (Cellular, Group)": 5.0,
        "8.01 Hospital Ward Room": 50.0,
        "8.02 Nurses' Station": 5.0,
        "8.03 Treatment Room": 5.0,
        "12.01 Circulation Area": 10.0,
        "12.02 Circulation Area 24h": 5.0,
        "12.03 Stairwell": 5.0,
        "12.04 Ancillary Room": 10.0,
        "12.07 WC": 5.0,
    },
    "IX Industrie": {
        "3.01 Office (Cellular, Group)": 5.0,
        "9.01 Production (Heavy Work)": 10.0,
        "9.02 Production (Light Work)": 50.0,
        "12.01 Circulation Area": 10.0,
        "12.02 Circulation Area 24h": 10.0,
        "12.03 Stairwell": 5.0,
        "12.04 Ancillary Room": 9.0,
        "12.07 WC": 1.0,
    },
    "X Lager": {
        "3.01 Office (Cellular, Group)": 5.0,
        "10.01 Warehouse": 70.0,
        "12.01 Circulation Area": 15.0,
        "12.04 Ancillary Room": 9.0,
        "12.07 WC": 1.0,
    },
    "XI Sportbaute": {
        "11.01 Gymnasium": 60.0,
        "12.01 Circulation Area": 10.0,
        "12.04 Ancillary Room": 10.0,
        "12.06 WC, Bathroom, Shower": 5.0,
        "12.07 WC": 5.0,
        "12.08 Changing Room, Shower": 10.0,
    },
    "XII Hallenbad": {
        "11.03 Swimming Hall": 60.0,
        "12.01 Circulation Area": 10.0,
        "12.04 Ancillary Room": 10.0,
        "12.07 WC": 5.0,
        "12.08 Changing Room, Shower": 10.0,
    },
    "XIII Parking": {
        "12.09 Parking Garage": 90.0,
        "12.01 Circulation Area": 5.0,
        "12.04 Ancillary Room": 5.0,
    },
    "Extra": {
        "12.04 Ancillary Room": 100.0,
    },
}


def _calculate_person(clo, met, wme, ta, tr, vel, rh, pa=0):
    """Calculate PMV, PPD and heat transfer balances based on ISO 7730."""
    if pa == 0:
        pa = rh * 10 * math.exp(16.6536 - 4030.183 / (ta + 235))
    icl = 0.155 * clo
    m = met * 58.15
    w = wme * 58.15
    mw = m - w
    fcl = 1 + 1.29 * icl if icl <= 0.078 else 1.05 + 0.645 * icl
    hcf = 12.1 * math.sqrt(vel)
    taa = ta + 273
    tra = tr + 273
    tcla = taa + (35.5 - ta) / (3.5 * (icl + 0.1))
    p1, p2, p3, p4 = icl * fcl, icl * fcl * 3.96, icl * fcl * 100, icl * fcl * taa
    p5 = 308.7 - 0.028 * mw + p2 * (tra / 100) ** 4
    xn = tcla / 100
    for _ in range(150):
        xf = (xn + xn) / 2
        hcn = 2.38 * abs(100 * xf - taa) ** 0.25
        hc = max(hcf, hcn)
        xn_new = (p5 + p4 * hc - p2 * xf ** 4) / (100 + p3 * hc)
        if abs(xn_new - xf) <= 0.00015:
            xn = xn_new
            break
        xn = xn_new
    tcl = 100 * xn - 273
    hl1 = 3.05 * 1e-3 * (5733 - 6.99 * mw - pa)
    hl2 = 0.42 * (mw - 58.15) if mw > 58.15 else 0
    hl3 = 1.7e-5 * m * (5867 - pa)
    hl4 = 0.0014 * m * (34 - ta)
    hl5 = 3.96 * fcl * (xn ** 4 - (tra / 100) ** 4)
    hl6 = fcl * hc * (tcl - ta)
    skin_area = 1.85
    q_met = skin_area * mw
    q_vap = skin_area * (hl1 + hl3)
    q_sens_conv = skin_area * (hl4 + hl6)
    q_sens_rad = skin_area * hl5
    q_sens = q_sens_conv + q_sens_rad
    q_sweat = q_met - (q_sens + q_vap)
    hf_vap = 2.43e6
    vapour = (q_vap + q_sweat) / hf_vap
    return (round(q_met, 3), round(q_sens, 3), round(3600 * 1000 * vapour, 3))


class ZoneDataProvider:
    def __init__(self):
        self._zones = ZONES
        self._buildings = BUILDINGS
        self._cache = {}

    def _process_dependencies(self, data: dict) -> dict:
        processed_data = copy.deepcopy(data)
        processed_data = self._process_dimensions(processed_data)
        processed_data = self._process_calendar(processed_data)
        processed_data = self._process_people(processed_data)
        processed_data = self._process_equipment(processed_data)
        processed_data = self._process_lighting(processed_data)
        processed_data = self._process_daylight(processed_data)
        processed_data = self._process_ventilation(processed_data)
        processed_data = self._process_water(processed_data)
        processed_data = self._process_schedules(processed_data)
        return processed_data

    def _process_dimensions(self, data: dict) -> dict:
        try:
            dims = data.get("dimensions", {})

            if dims.get("room_length") is not None and dims.get("room_depth") is not None:
                if dims["room_length"] != dims["room_depth"]:
                    dims["external_walls_length"] = dims["external_walls"] - 1.0
                    dims["external_walls_depth"] = 1.0
                else:
                    dims["external_walls_length"] = dims["external_walls"]
                    dims["external_walls_depth"] = 0.0

            dims["net_floor_area"] = dims["room_length"] * dims["room_depth"]
            dims["thermal_envelope_area"] = (dims["room_length"] * dims["external_walls_length"] + dims["room_depth"] *
                                             dims["external_walls_depth"]) * dims["room_height"] / dims[
                                                "gross_to_net_factor"]
            dims["window_to_gross_facade_ratio"] = dims["glass_percentage"] / dims[
                "reduction_factor_window_frame"] / 100
            dims["glass_area"] = dims["room_length"] * dims["room_height"] * dims["glass_percentage"] / 100 / dims[
                "gross_to_net_factor"]
            dims["window_area"] = dims["glass_area"] / dims["reduction_factor_window_frame"]
            dims["opaque_area"] = dims["thermal_envelope_area"] - dims["window_area"]
            dims["glass_to_floor_ratio"] = dims["glass_area"] / dims["net_floor_area"]
        except (TypeError, KeyError) as e:
            print(f"Warning: Could not calculate dimensions. Error: {e}")
        return data

    def _process_people(self, data: dict) -> dict:
        try:
            people = data.get("people", {})
            climate = data.get("climate", {})
            people["co2_emission"] = 17 * people["activity_level"]
            if people["area_per_person"] > 0:
                people["occupancy_density"] = 1 / people["area_per_person"]

            people["occupancy_usage_hours"] = sum(1 for h in people["schedule_occupancy"] if h > 0)
            people["occupancy_full_load_hours"] = sum(people["schedule_occupancy"])

            def _calculate_air_speed(temp: float) -> float:
                return round((0.001 * (temp ** 2) - 0.036 * temp + 0.439) if temp > 0 else 0, 3)

            climate["air_velocity"] = {
                "cooling_case": _calculate_air_speed(climate["design_temperature"]["cooling_case"]),
                "heating_case": _calculate_air_speed(climate["design_temperature"]["heating_case"])
            }
            gains = {
                "cooling": _calculate_person(people["clothing"]["cooling_case"], people["activity_level"], 0,
                                             climate["design_temperature"]["cooling_case"],
                                             climate["design_temperature"]["cooling_case"],
                                             climate["air_velocity"]["cooling_case"],
                                             climate["relative_humidity"]["cooling_case"]),
                "heating": _calculate_person(people["clothing"]["heating_case"], people["activity_level"], 0,
                                             climate["design_temperature"]["heating_case"],
                                             climate["design_temperature"]["heating_case"],
                                             climate["air_velocity"]["heating_case"],
                                             climate["relative_humidity"]["heating_case"]),
            }
            people["total_heat_emission"] = gains["cooling"][0]
            people["sensible_heat_emission"] = {"cooling_case": gains["cooling"][1],
                                                "heating_case": gains["heating"][1]}

            people["specific_sensible_heat_emission"] = (gains["cooling"][1] + gains["heating"][1]) / 2 * people[
                "occupancy_density"]
            people["schedule_occupancy_heat"] = (
                        people["specific_sensible_heat_emission"] * np.array(people["schedule_occupancy"])).tolist()
            people["moisture_production_person"] = {"cooling_case": gains["cooling"][2],
                                                    "heating_case": gains["heating"][2]}
        except (TypeError, KeyError, ZeroDivisionError) as e:
            print(f"Warning: Could not calculate people data. Error: {e}")
        return data

    def _process_calendar(self, data: dict) -> dict:
        try:
            calendar = data.get("calendar", {})
            calendar["non_usage_days_per_year"] = 52 * calendar["days_off_per_week"]
            calendar["usage_days_per_year"] = 365 - calendar["non_usage_days_per_year"]
            calendar["simultaneous_factor"] = statistics.mean(calendar["monthly_simultaneous_profile"])
        except (TypeError, KeyError) as e:
            print(f"Warning: Could not calculate calendar data. Error: {e}")
        return data

    def _process_equipment(self, data: dict) -> dict:
        try:
            equip = data.get("equipment", {})
            calendar = data.get("calendar", {})
            equip["heat_gain_equipment"] = equip["electrical_power_equipment"]
            equip["equipment_steady_state_load"] = min(equip["schedule_equipment"])
            equip["equipment_day_full_load_hours"] = sum(equip["schedule_equipment"])
            equip["equipment_off_day_full_load_hours"] = 24 * equip["equipment_steady_state_load"]
            equip["equipment_daily_energy"] = equip["equipment_day_full_load_hours"] * equip[
                "electrical_power_equipment"]
            annual_hours = (calendar["usage_days_per_year"] * equip["equipment_day_full_load_hours"] +
                            calendar["non_usage_days_per_year"] * equip["equipment_off_day_full_load_hours"])
            equip["equipment_annual_hours"] = calendar["simultaneous_factor"] * annual_hours
            equip["equipment_annual_energy"] = equip["equipment_annual_hours"] * equip["electrical_power_equipment"]
            equip["process_annual_energy"] = equip["equipment_annual_hours"] * equip.get("process_systems_power", 0.0)
            equip["equipment_process_annual_energy"] = equip["equipment_annual_hours"] * (
                        equip["electrical_power_equipment"] + equip.get("process_systems_power", 0.0))

            equip["schedule_equipment_power"] = (np.array(equip["schedule_equipment"]) * (
                        equip["electrical_power_equipment"] + equip.get("process_systems_power", 0.0))).tolist()
            equip["schedule_equipment_heat"] = (
                        np.array(equip["schedule_equipment"]) * (equip["heat_gain_equipment"])).tolist()
        except (TypeError, KeyError) as e:
            print(f"Warning: Could not calculate equipment data. Error: {e}")
        return data

    def _process_lighting(self, data: dict) -> dict:
        try:
            physics = data.get("building_physics", {})
            light = data.get("lighting", {})
            dims = data.get("dimensions", {})
            people = data.get("people", {})

            light["reference_illuminance"] = light["illuminance"] * light["correction_factor_k0"]
            light["room_index"] = (dims["room_length"] * dims["room_depth"]) / (
                        (dims["room_height"] - light["evaluation_plane"]) * (dims["room_length"] + dims["room_depth"]))
            if physics["type"] == "Target":
                light["room_efficiency_factor"] = 1.35 * (1 - (1 / (light["room_index"] + 1)))
            else:
                light["room_efficiency_factor"] = 1.25 * (1 - (1 / (light["room_index"] + 1)))
            light["usage_hours_day"] = sum(1 for h in people["schedule_occupancy"][7:18] if h > 0)

            light["usage_hours_total_profile"] = (
                ([0.0] * 7 + [1 if h > 0 else 0 for h in people["schedule_occupancy"][7:21]] + [0.0] * 3) if light[
                    "is_residential"]
                else [1 if h > 0 else 0 for h in people["schedule_occupancy"]])
            light["usage_hours_total"] = sum(light["usage_hours_total_profile"])
            light["usage_hours_night"] = 0 if light["is_server_or_cooling"] else max(0,
                                                                                     light["usage_hours_total"] - light[
                                                                                         "usage_hours_day"])
            light["power_lighting"] = light["reference_illuminance"] / (
                        light["maintenance_factor"] * light["room_efficiency_factor"] * light["lamp_luminous_efficacy"])

        except (TypeError, KeyError, ZeroDivisionError) as e:
            print(f"Warning: Could not calculate lighting power. Error: {e}")
        return data

    def _process_daylight(self, data: dict) -> dict:
        try:
            people = data.get("people", {})
            daylight = data.get("daylight", {})
            dims = data.get("dimensions", {})
            calendar = data.get("calendar", {})
            physics = data.get("building_physics", {})
            light = data.get("lighting", {})

            if daylight.get("correction_factor_presence_control") is None:
                presence_map = {"DP": 1.0, "NP": 0.5, "SP": 0.4}
                daylight["correction_factor_presence_control"] = presence_map.get(daylight["presence_type"], 1.0)

            daylight["k_t_light"] = 0.7 / physics["light_transmission_factor"]
            daylight["k_li_light"] = 0.8 + 0.2 / (dims["room_height"] - daylight["h_st_light"] - 1.8)
            daylight["k_b_light"] = min(2, 1 / (1 - (0.25 * daylight["a_b_light"])))
            daylight["glass_ratio_max_daylight"] = max(0.175, 0.35 * (0.375 + (light["reference_illuminance"] / 800)))

            daylight["t_light_min"] = min(11,
                                          2 * daylight["k_c_light"] * daylight["k_re_light"] * daylight["k_t_light"] *
                                          max(daylight["k_li_light"], daylight["k_b_light"]) * daylight["k_sp1_light"] *
                                          daylight["k_sp2_light"] * daylight["k_sur_light"])

            if dims["glass_to_floor_ratio"] > daylight["glass_ratio_max_daylight"]:
                daylight["t_light_11"] = daylight["t_light_min"]
            else:
                daylight["t_light_11"] = 0.5 * ((11 - daylight["t_light_min"]) * math.cos(
                    math.pi * dims["glass_to_floor_ratio"] / daylight["glass_ratio_max_daylight"]) + (
                                                            11 + daylight["t_light_min"]))

            daylight["t_light_present"] = daylight["correction_factor_presence_control"] * (
                        daylight["t_light_11"] * light["usage_hours_day"] / 11 + light["usage_hours_night"]) * daylight[
                                              "simultaneity_factor"]

            light["lighting_annual_hours"] = calendar["usage_days_per_year"] * daylight["t_light_present"] * calendar[
                "simultaneous_factor"]
            light["lighting_annual_energy"] = light["power_lighting"] * light["lighting_annual_hours"]

            def create_lighting_schedule_clipped(t_light, schedule_occupancy, usage_hours_profile):
                """
                Creates a lighting schedule using an iterative scaling and clipping method.

                This method is simple and efficient. It finds a single scaling factor
                that, when applied to a weighted profile and then clipped between 0 and 1,
                results in a schedule that sums exactly to t_light.

                Args:
                    t_light (float): The total hours of artificial light needed per day.
                    schedule_occupancy (list): A list of 24 floats (0.0 to 1.0) for occupancy.

                Returns:
                    list: A list of 24 floats for the lighting schedule.
                """
                schedule_occupancy = np.array(schedule_occupancy)

                # --- Edge Case Handling ---
                # If no light is needed, the schedule is all zeros.
                if t_light <= 0:
                    return [0.0] * 24

                # If light is needed more than total occupancy, cap it.
                # The schedule simply becomes the occupancy schedule.
                total_occupancy_hours = np.sum(schedule_occupancy)
                if t_light >= total_occupancy_hours:
                    return schedule_occupancy.tolist()

                # --- 1. Create the Base Profile ---
                # A simplified inverse daylight profile (higher need in morning/evening)
                inverse_daylight_profile = np.array(
                    [1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 0.8, 0.6, 0.4, 0.2, 0.1, 0.05, 0.05, 0.1, 0.2, 0.4, 0.6, 0.8, 1.0,
                     1.0, 1.0, 1.0, 1.0, 1.0])

                # The lighting need is high when occupancy is high and daylight is low.
                lighting_need_profile = schedule_occupancy * inverse_daylight_profile * usage_hours_profile

                # --- 2. Iteratively Find the Correct Scaling Factor ---
                # Start with a reasonable guess for the scaling factor.
                scaling_factor = 1.0

                # Iterate a fixed number of times to find the correct scale. 30 is plenty.
                for _ in range(10):
                    # Apply the current scaling factor and then clip the result.
                    schedule_lighting = np.clip(lighting_need_profile * scaling_factor, 0, 1)

                    # Check the sum and see how close we are.
                    current_sum = np.sum(schedule_lighting)

                    # If we are very close to the target, we are done.
                    if abs(current_sum - t_light) < 1e-6:
                        break

                    # Adjust the scaling factor for the next iteration.
                    # If the sum is too low, the factor needs to be higher, and vice-versa.
                    if current_sum > 0:
                        scaling_factor = scaling_factor * (t_light / current_sum)

                return schedule_lighting.tolist()

            # Distribute the total lighting hours based on the normalized profile.
            light["schedule_lighting"] = create_lighting_schedule_clipped(daylight["t_light_present"],
                                                                          people["schedule_occupancy"],
                                                                          light["usage_hours_total_profile"])
            light["schedule_lighting_power"] = (light["power_lighting"] * np.array(light["schedule_lighting"])).tolist()


        except (TypeError, KeyError, ZeroDivisionError) as e:
            print(f"Warning: Could not calculate daylighting. Error: {e}")
        return data

    def _process_ventilation(self, data: dict) -> dict:
        try:
            vent = data.get("ventilation", {})
            people = data.get("people", {})
            calendar = data.get("calendar", {})
            physics = data.get("building_physics", {})

            co2_map = {1: 550, 2: 800, 3: 1350, 4: 1350}
            vent["max_co2_concentration"] = co2_map.get(vent["indoor_air_quality_category"], 800)
            vent["max_co2_concentration"] = 700
            vent["hygiene_related_outdoor_air_flow"] = people["co2_emission"] / (
                        vent["max_co2_concentration"] * 1e-6) / 1000
            vent["ventilation_rate_person"] = vent["hygiene_related_outdoor_air_flow"] * people.get("occupancy_density",
                                                                                                    0)

            vent_building_map = {1: 1.0, 2: 0.7, 3: 0.4,
                                 4: 0.3}  # ventilation rate for emissions from building, l/(s·m²)
            pollution_factor = 0.5 if vent["emission_category"] == 1 else 2.0 if vent["emission_category"] == 3 else 1.0
            vent["ventilation_rate_building"] = 3.6 * pollution_factor * vent_building_map[vent["emission_category"]]

            vent["ventilation_rate_building"] = vent["ventilation_rate_non_person"]  # Simplified as per original logic
            vent["ventilation_rate_total"] = vent["ventilation_rate_person"] + vent["ventilation_rate_building"] + vent[
                "process_related_outdoor_air_flow"]

            control_map = {"einstufig": "single-stage", "zweistufig": "two-stage", "stufenlos": "variable",
                           "kein": "none"}

            # vent["ventilation_control_type"] = control_map.get(vent.get("airflow_control_strategy"), "unknown")

            def vent_schedule_control(schedule_occ, control):
                # einstufig Luftungsprofil
                length = len(schedule_occ)
                control_schedule = [0.0] * length

                for i in range(length):
                    i_minus_2 = (i - 2 + length) % length  # Wrap around for index -2
                    i_minus_1 = (i - 1 + length) % length  # Wrap around for index -1
                    i_plus_1 = (i + 1) % length  # Wrap around for index +1
                    i_plus_2 = (i + 2) % length  # Wrap around for index +2

                    if (schedule_occ[i_minus_2] > 0 or
                            schedule_occ[i_minus_1] > 0 or
                            schedule_occ[i] > 0 or
                            schedule_occ[i_plus_1] > 0 or
                            schedule_occ[i_plus_2] > 0):

                        if control == "IDA-C6":
                            control_schedule[i] = max(schedule_occ[i], 0.25) if schedule_occ[i] > 0 else 0.25
                        elif control == "IDA-C4":
                            control_schedule[i] = 1.0 if schedule_occ[i] > 0.5 else 0.667
                        elif control == "IDA-C3":
                            control_schedule[i] = 1.0
                        else:
                            control_schedule[i] = 1.0 if schedule_occ[i] > 0 else 0.0
                    else:
                        control_schedule[i] = 0.0

                return control_schedule

            if vent["airflow_control_strategy"] != "kein":
                if physics["type"] == "Standard":
                    if vent["ventilation_rate_total"] < 3:
                        vent["airflow_control_strategy"] = "IDA-C3"
                    elif vent["ventilation_rate_total"] < 6:
                        vent["airflow_control_strategy"] = "IDA-C4"
                    else:
                        vent["airflow_control_strategy"] = "IDA-C6"
                elif physics["type"] == "Target":
                    if vent["ventilation_rate_total"] < 3:
                        vent["airflow_control_strategy"] = "IDA-C4"
                    elif vent["ventilation_rate_total"] < 6:
                        vent["airflow_control_strategy"] = "IDA-C6"
                    else:
                        vent["airflow_control_strategy"] = "IDA-C6"
                else:
                    if vent["ventilation_rate_total"] < 3:
                        vent["airflow_control_strategy"] = "IDA-C3"
                    else:
                        vent["airflow_control_strategy"] = "IDA-C4"

            vent["schedule_ventilation"] = vent_schedule_control(people["schedule_occupancy"],
                                                                 vent["airflow_control_strategy"])
            vent["schedule_ventilation_air"] = np.array(vent["schedule_ventilation"]) * vent["ventilation_rate_total"]

            if vent["airflow_control_strategy"] == "IDA-C3":
                vent["ventilation_control_type"] = "einstufig"
                vent["schedule_ventilation_fan"] = vent["schedule_ventilation"]

            elif vent["airflow_control_strategy"] == "IDA-C4":
                vent["ventilation_control_type"] = "zweistufig"
                vent["schedule_ventilation_fan"] = [x ** 2.5 for x in vent["schedule_ventilation"]]

            elif vent["airflow_control_strategy"] == "IDA-C6":
                vent["ventilation_control_type"] = "stufenlos"
                vent["schedule_ventilation_fan"] = [x ** 1.5 for x in vent["schedule_ventilation"]]
            else:
                vent["ventilation_control_type"] = "kein"
                vent["schedule_ventilation_fan"] = [0.0] * 24

            vent["ventilation_annual_hours"] = calendar["usage_days_per_year"] * sum(vent["schedule_ventilation"])
            vent["ventilation_power"] = vent["ventilation_rate_total"] * vent["fan_power"]
            vent["schedule_ventilation_power"] = [x * vent["ventilation_rate_total"] for x in
                                                  vent["schedule_ventilation_fan"]]
            vent["ventilation_electricity_annual_hours"] = calendar["usage_days_per_year"] * sum(
                vent["schedule_ventilation_fan"])
            vent["ventilation_annual_power"] = vent["ventilation_electricity_annual_hours"] * vent["ventilation_power"]
        except (TypeError, KeyError, ZeroDivisionError) as e:
            print(f"Warning: Could not calculate ventilation. Error: {e}")
        return data

    def _process_schedules(self, data: dict) -> dict:
        try:
            calendar = data.get("calendar", {})
            people = data.get("people", {})
            equip = data.get("equipment", {})
            light = data.get("lighting", {})
            vent = data.get("ventilation", {})

            def create_annual_usage_profile(daily_profile: list[float], off_days: int) -> list[float]:
                """
                Generates an annual hourly usage profile from a 24-hour profile considering weekends.

                Args:
                    schedule: list of 24 values (hourly profile for a weekday).
                    off_days: number of weekly off-days (0 = no weekends, 6 = all days are off).
                """
                if len(daily_profile) != 24:
                    raise ValueError("The 'daily_profile' must contain exactly 24 values.")

                # Clip off_days to [0, 6]
                off_days = max(0, min(off_days, 6))
                # Define which days are off (last `off_days` days of week)
                off_day_indices = {(6 - i) % 7 for i in range(off_days)}  # e.g. {6, 5} for 2

                # Determine the steady value for off-days by finding the minimum of the profile.
                day_off_value = min(daily_profile)
                annual_profile = []

                for day_of_year in range(365):
                    day_of_week = day_of_year % 7  # Monday=0 ... Sunday=6

                    # Check if the current day is a designated off-day or a holiday.
                    if day_of_week in off_day_indices:
                        # For off-days, append the minimal value for all 24 hours.
                        annual_profile.extend([day_off_value] * 24)
                    else:
                        # For regular days, append the provided daily profile.
                        annual_profile.extend(daily_profile)
                return annual_profile

            calendar["schedule_occupancy_annual"] = create_annual_usage_profile(people["schedule_occupancy"],
                                                                                calendar["days_off_per_week"])
            calendar["schedule_occupancy_heat_annual"] = create_annual_usage_profile(people["schedule_occupancy_heat"],
                                                                                     calendar["days_off_per_week"])
            calendar["schedule_equipment_power_annual"] = create_annual_usage_profile(equip["schedule_equipment_power"],
                                                                                      calendar["days_off_per_week"])
            calendar["schedule_lighting_power_annual"] = create_annual_usage_profile(light["schedule_lighting_power"],
                                                                                     calendar["days_off_per_week"])
            # calendar["schedule_internal_load_annual"] = (np.array(calendar["schedule_occupancy_heat_annual"]) + np.array(calendar["schedule_equipment_power_annual"]) + np.array(calendar["schedule_lighting_power_annual"])).tolist()
            calendar["schedule_ventilation_annual"] = create_annual_usage_profile(vent["schedule_ventilation_air"],
                                                                                  calendar["days_off_per_week"])
            calendar["schedule_ventilation_power_annual"] = create_annual_usage_profile(
                vent["schedule_ventilation_power"], calendar["days_off_per_week"])

        except (TypeError, KeyError) as e:
            print(f"Warning: Could not calculate calendar data. Error: {e}")
        return data

    def _process_water(self, data: dict) -> dict:
        try:
            water = data.get("water", {})
            people = data.get("people", {})
            calendar = data.get("calendar", {})

            if (water.get("dhw_demand_per_unit_l_d") is not None and water.get("units_per_person") is not None):
                water["dhw_demand_per_person_l_d"] = (water["dhw_demand_per_unit_l_d"] * water["units_per_person"])

            if (water.get("dhw_demand_per_person_l_d") is not None and water.get("water_to_dhw_ratio") is not None):
                water["water_demand_per_person_l_d"] = (water["dhw_demand_per_person_l_d"] * water["water_to_dhw_ratio"])

            if (
                    water.get("dhw_demand_per_person_l_d") is not None and
                    people.get("area_per_person") not in (None, 0) and
                    calendar.get("usage_days_per_year") is not None and
                    calendar.get("simultaneous_factor") is not None
            ):
                water["annual_dhw_volume_l_m2_year"] = (
                        water["dhw_demand_per_person_l_d"]
                        * calendar["usage_days_per_year"]
                        * calendar["simultaneous_factor"]
                        / people["area_per_person"]
                )

                delta_t = (water.get("hot_water_temperature_c", 60.0) - water.get("cold_water_temperature_c", 10.0))

                water["annual_dhw_energy_kwh_m2_year"] = (
                        water["annual_dhw_volume_l_m2_year"]
                        * delta_t
                        * 4.187
                        / 3600.0
                )

            if (
                    water.get("water_demand_per_person_l_d") is not None and
                    people.get("area_per_person") not in (None, 0) and
                    calendar.get("usage_days_per_year") is not None and
                    calendar.get("simultaneous_factor") is not None
            ):
                water["annual_water_volume_l_m2_year"] = (
                        water["water_demand_per_person_l_d"]
                        * calendar["usage_days_per_year"]
                        * calendar["simultaneous_factor"]
                        / people["area_per_person"]
                )

        except (TypeError, KeyError, ZeroDivisionError) as e:
            print(f"Warning: Could not calculate water data. Error: {e}")
        return data


    # def get_zone_data(self, room_category: str, standard: str) -> dict:
    #     if room_category not in self._zones:
    #         raise ValueError(f"Zone '{room_category}' not found.")
    #     if standard not in ['Standard', 'Target', 'Existing']:
    #          raise ValueError(f"Standard '{standard}' is not valid.")

    #     zone_config = self._zones[room_category]
    #     merged_data = copy.deepcopy(zone_config.get('base', {}))
    #     overrides = zone_config.get('overrides', {}).get(standard, {})

    #     for key, value in overrides.items():
    #         if isinstance(value, dict) and key in merged_data:
    #             merged_data[key].update(value)
    #         else:
    #             merged_data[key] = value

    #     final_data = self._process_dependencies(merged_data)
    #     return final_data

    #     def get_building_data(self, building_category: str, standard: str):
    #             """
    #             Aggregates room data to the building level, producing a comprehensive summary
    #             of physical properties, energy metrics, and annual hourly schedules.

    #             Args:
    #                 building_category (str): The name of the building type (e.g., "I.1 MFH").
    #                 standard (str): The standard to apply ('Standard', 'Target', or 'Existing').

    #             Returns:
    #                 dict: A dictionary containing the aggregated building data, matching the
    #                     specified JSON structure.
    #             """
    #             if building_category not in self._buidlings:
    #                 raise ValueError(f"Building category '{building_category}' not found.")
    #             if standard not in ['Standard', 'Target', 'Existing']:
    #                 raise ValueError(f"Standard '{standard}' is not valid.")

    #             building_composition = self._buidlings[building_category]

    #             # NOTE: EBF_RATIO is Net Floor Area (NGF) / Energy Reference Area (EBF)
    #             # It's used to convert metrics from per-NGF to per-EBF.
    #             EBF_RATIO = 0.8
    #             # NOT_OCCUPIED_ROOMS defines categories excluded from occupancy aggregation
    #             NOT_OCCUPIED_ROOMS = {"3.03 Meeting Room", "4.02 Staff Room", "4.03 Library", "12.05 Kitchen, Tea Kitchen"}

    #             # --- 1. Initialize Accumulators for Schedules (Extensive Properties) ---
    #             schedules = {
    #                 "occupancy_p_m2": np.zeros(8760),
    #                 "sensible_heat_emission_w_m2": np.zeros(8760),
    #                 "equipment_power_w_m2": np.zeros(8760),
    #                 "equipment_heat_w_m2": np.zeros(8760), # Assumes your provider calculates this
    #                 "lighting_power_w_m2": np.zeros(8760),
    #                 "ventilation_air_m3_h_m2": np.zeros(8760),
    #                 "ventilation_power_w_m2": np.zeros(8760),
    #             }

    #             # --- 2. Initialize Accumulators for Scalar Values ---
    #             scalars = {
    #                 # Building Physics (Intensive)
    #                 "u_value_window": 0.0, "u_value_opaque": 0.0, "g_value_glazing": 0.0,
    #                 "g_value_total": 0.0, "heat_storage_capacity": 0.0, "infiltration": 0.0,
    #                 # Dimensions (Intensive)
    #                 "glass_to_floor_ratio": 0.0, "window_to_gross_facade_ratio": 0.0,
    #                 # Climate (Intensive)
    #                 "temp_cool": 0.0, "temp_heat": 0.0,
    #                 # People (Extensive, handled via density)
    #                 "occupancy_density": 0.0, "sensible_heat_person_w_m2": 0.0,
    #                 # Equipment (Extensive)
    #                 "elec_power_equip": 0.0, "proc_sys_power": 0.0, "equip_annual_energy": 0.0, "process_annual_energy": 0.0,
    #                 # Lighting (Extensive)
    #                 "power_lighting": 0.0, "lighting_annual_energy": 0.0,
    #                 # Ventilation (Extensive)
    #                 "vent_rate_total": 0.0, "vent_annual_power": 0.0,
    #                 # Ventilation (Intensive)
    #                 "fan_power": 0.0, "heat_recovery_efficiency": 0.0,
    #                 # Water (Intensive)
    #                 "dhw_demand_person": 0.0,
    #                 # Counter for weighted average of DHW
    #                 "total_person_weight": 0.0,
    #             }

    #             # --- 3. Iterate Through Zones, Aggregate Data ---
    #             for room_category, ngf_percentage in building_composition.items():
    #                 weight = ngf_percentage / 100.0
    #                 zone_data = self.get_zone_data(room_category, standard)

    #                 # Extract data for easier access
    #                 dims = zone_data.get("dimensions", {})
    #                 phys = zone_data.get("building_physics", {})
    #                 clim = zone_data.get("climate", {})
    #                 ppl = zone_data.get("people", {})
    #                 equip = zone_data.get("equipment", {})
    #                 light = zone_data.get("lighting", {})
    #                 vent = zone_data.get("ventilation", {})
    #                 wat = zone_data.get("water", {})
    #                 cal = zone_data.get("calendar", {})

    #                 # --- Update Schedules ---
    #                 # NOTE: This assumes 'schedule_equipment_heat_annual' is calculated in your provider
    #                 # based on the logic discussed (using heat_gain_equipment).
    #                 if ("schedule_occupancy_annual" in cal) and (room_category not in NOT_OCCUPIED_ROOMS):
    #                     schedules["occupancy_p_m2"] += np.array(cal["schedule_occupancy_annual"]) * ppl.get("occupancy_density", 0.0) * weight
    #                     schedules["sensible_heat_emission_w_m2"] += np.array(cal["schedule_occupancy_heat_annual"]) * weight
    #                 if "schedule_equipment_power_annual" in cal:
    #                     schedules["equipment_power_w_m2"] += np.array(cal["schedule_equipment_power_annual"]) * weight
    #                     schedules["equipment_heat_w_m2"] += np.array(cal["schedule_equipment_power_annual"]) * (equip.get('heat_gain_equipment', 0) / (equip.get('electrical_power_equipment', 1) + equip.get('process_systems_power', 0))) * weight if (equip.get('electrical_power_equipment', 0) + equip.get('process_systems_power', 0)) > 0 else np.zeros(8760)

    #                 if "schedule_lighting_power_annual" in cal:
    #                     schedules["lighting_power_w_m2"] += np.array(cal["schedule_lighting_power_annual"]) * weight
    #                 if "schedule_ventilation_annual" in cal:
    #                     schedules["ventilation_air_m3_h_m2"] += np.array(cal["schedule_ventilation_annual"]) * weight
    #                     schedules["ventilation_power_w_m2"] += np.array(cal["schedule_ventilation_power_annual"]) * weight

    #                 # --- Update Scalar Values ---
    #                 scalars["u_value_window"] += phys.get("u_value_window", 0.0) * weight
    #                 scalars["u_value_opaque"] += phys.get("u_value_opaque_components", 0.0) * weight
    #                 scalars["g_value_glazing"] += phys.get("g_value_glazing", 0.0) * weight
    #                 scalars["g_value_total"] += phys.get("g_value_total", 0.0) * weight
    #                 scalars["heat_storage_capacity"] += phys.get("heat_storage_capacity", 0.0) * weight
    #                 scalars["glass_to_floor_ratio"] += dims.get("glass_to_floor_ratio", 0.0) * weight
    #                 scalars["window_to_gross_facade_ratio"] += dims.get("window_to_gross_facade_ratio", 0.0) * weight
    #                 scalars["temp_cool"] += clim.get("design_temperature", {}).get("cooling_case", 0.0) * weight
    #                 scalars["temp_heat"] += clim.get("design_temperature", {}).get("heating_case", 0.0) * weight
    #                 if room_category not in NOT_OCCUPIED_ROOMS:
    #                     scalars["occupancy_density"] += ppl.get("occupancy_density", 0.0) * weight
    #                     scalars["sensible_heat_person_w_m2"] += ppl.get("specific_sensible_heat_emission", 0.0) * weight
    #                 scalars["elec_power_equip"] += equip.get("electrical_power_equipment", 0.0) * weight
    #                 scalars["proc_sys_power"] += equip.get("process_systems_power", 0.0) * weight
    #                 scalars["equip_annual_energy"] += equip.get("equipment_annual_energy", 0.0) * weight
    #                 scalars["process_annual_energy"] += equip.get("process_annual_energy", 0.0) * weight
    #                 scalars["power_lighting"] += light.get("power_lighting", 0.0) * weight
    #                 scalars["lighting_annual_energy"] += light.get("lighting_annual_energy", 0.0) * weight
    #                 scalars["vent_rate_total"] += vent.get("ventilation_rate_total", 0.0) * weight
    #                 scalars["infiltration"] += vent.get("infiltration", 0.0) * weight
    #                 scalars["fan_power"] += vent.get("fan_power", 0.0) * weight
    #                 scalars["heat_recovery_efficiency"] += vent.get("heat_recovery_efficiency", 0.0) * weight
    #                 scalars["vent_annual_power"] += vent.get("ventilation_annual_power", 0.0) * weight

    #                 # Weighted average for DHW requires tracking total person-density
    #                 if wat.get("dhw_demand_per_person_l_d") is not None and ppl.get("occupancy_density", 0.0) > 0:
    #                     person_weight = ppl.get("occupancy_density", 0.0) * weight
    #                     scalars["dhw_demand_person"] += wat["dhw_demand_per_person_l_d"] * person_weight
    #                     scalars["total_person_weight"] += person_weight

    #             # --- 4. Finalize Calculations and Apply EBF_RATIO ---

    #             # Normalize DHW demand
    #             if scalars["total_person_weight"] > 0:
    #                 avg_dhw = scalars["dhw_demand_person"] / scalars["total_person_weight"]
    #             else:
    #                 avg_dhw = 0.0

    #             # Calculate inverse of density to get area_per_person
    #             if scalars["occupancy_density"] > 0:
    #                 # Result is in m2_NGF/person, convert to m2_EBF/person
    #                 avg_area_per_person = (1 / scalars["occupancy_density"]) / EBF_RATIO
    #             else:
    #                 avg_area_per_person = 0.0

    #             # Apply EBF Ratio to extensive properties' schedules
    #             for key in schedules:
    #                 schedules[key] *= EBF_RATIO

    #             # Calculate final composite schedules
    #             total_internal_load_w_m2 = (schedules["sensible_heat_emission_w_m2"] +
    #                                         schedules["equipment_heat_w_m2"] +
    #                                         schedules["lighting_power_w_m2"])

    #             total_electricity_w_m2 = (schedules["equipment_power_w_m2"] +
    #                                     schedules["lighting_power_w_m2"] +
    #                                     schedules["ventilation_power_w_m2"])

    #             # --- 5. Construct Final JSON-Compliant Dictionary ---
    #             final_output = {
    #                 "inputs": {
    #                     "building_archetype": building_category,
    #                     "standard": standard,
    #                 },
    #                 "dimensions": {
    #                     "window_distribution":
    #                     {
    #                         "overall_gross_glazing_ratio": round(scalars["window_to_gross_facade_ratio"], 2),
    #                         "north": 0.30,
    #                         "south": 0.60,
    #                         "east": 0.05,
    #                         "west": 0.05,
    #                     },
    #                     "average_glass_to_floor_ratio": round(scalars["glass_to_floor_ratio"], 2),
    #                 },
    #                 "building_physics": {
    #                     "u_value_roof_w_m2k": round(scalars["u_value_opaque"], 2),
    #                     "u_value_wall_w_m2k": round(scalars["u_value_opaque"], 2),
    #                     "u_value_floor_w_m2k": round(scalars["u_value_opaque"], 2),
    #                     "u_value_window_w_m2k": round(scalars["u_value_window"], 2),
    #                     "u_value_door_w_m2k": round(scalars["u_value_opaque"], 2),
    #                     "average_u_value_opaque_components_w_m2k": round(scalars["u_value_opaque"], 2),
    #                     "average_g_value_glazing": round(scalars["g_value_glazing"], 2),
    #                     "average_g_value_total": round(scalars["g_value_total"], 2),
    #                     "average_heat_storage_capacity_wh_m2k": round(scalars["heat_storage_capacity"], 1),
    #                 },
    #                 "climate": {
    #                     "average_design_temperature": {
    #                         "cooling_case_c": round(scalars["temp_cool"], 1),
    #                         "heating_case_c": round(scalars["temp_heat"], 1),
    #                     }
    #                 },
    #                 "people": {
    #                     "average_area_per_person_m2_p": round(avg_area_per_person, 1),
    #                     "average_sensible_heat_emission_w_m2": round(scalars["sensible_heat_person_w_m2"] * EBF_RATIO, 2),
    #                     # "occupancy_p_m2": schedules["occupancy_p_m2"].tolist(),
    #                     "sensible_heat_emission_w_m2": schedules["sensible_heat_emission_w_m2"].tolist(),
    #                 },
    #                 "equipment": {
    #                     "average_electrical_power_equipment_w_m2": round(scalars["elec_power_equip"] * EBF_RATIO, 2),
    #                     "average_process_systems_power_w_m2": round(scalars["proc_sys_power"] * EBF_RATIO, 2),
    #                     "equipment_annual_energy_kwh_m2_year": round(scalars["equip_annual_energy"] * EBF_RATIO / 1000, 1),
    #                     "process_annual_energy_kwh_m2_year": round(scalars["process_annual_energy"] * EBF_RATIO / 1000, 1),
    #                     "equipment_power_w_m2": schedules["equipment_power_w_m2"].tolist(),
    #                     "equipment_heat_w_m2": schedules["equipment_heat_w_m2"].tolist(),
    #                 },
    #                 "lighting": {
    #                     "average_power_lighting_w_m2": round(scalars["power_lighting"] * EBF_RATIO, 2),
    #                     "lighting_annual_energy_kwh_m2_year": round(scalars["lighting_annual_energy"] * EBF_RATIO / 1000, 1),
    #                     "lighting_power_w_m2": schedules["lighting_power_w_m2"].tolist(),
    #                 },
    #                 "ventilation": {
    #                     "average_ventilation_rate_total_m3_h_m2": round(scalars["vent_rate_total"] * EBF_RATIO, 2),
    #                     "infiltration_ach": round(scalars["infiltration"], 2),
    #                     "average_fan_power_wh_m3h": round(scalars["fan_power"], 2),
    #                     "average_heat_recovery_efficiency": round(scalars["heat_recovery_efficiency"], 2),
    #                     "ventilation_annual_power_kwh_m2_year": round(scalars["vent_annual_power"] * EBF_RATIO / 1000, 1),
    #                     "ventilation_air_m3_h_m2": schedules["ventilation_air_m3_h_m2"].tolist(),
    #                     "ventilation_power_w_m2": schedules["ventilation_power_w_m2"].tolist(),
    #                 },
    #                 "water": {
    #                     "average_dhw_demand_per_person_l_d": round(avg_dhw, 1),
    #                 },
    #                 "total_performance": {
    #                     "total_annual_electricity_kwh_m2_year": round(np.sum(total_electricity_w_m2) / 1000, 1),
    #                     "total_annual_internal_gains_kwh_m2_year": round(np.sum(total_internal_load_w_m2) / 1000, 1),
    #                     "total_internal_load_w_m2": total_internal_load_w_m2.tolist(),
    #                     "total_electricity_w_m2": total_electricity_w_m2.tolist(),
    #                 }
    #             }
    #             return final_output

    def get_building_data_cached(self, building_category: str, standard: str):
        """
        Calculates the full complex JSON structure for a building type.
        Uses caching to ensure we only calculate unique types once.
        """
        cache_key = (building_category, standard)

        # 1. Fast Return if calculated before
        if cache_key in self._cache:
            return copy.deepcopy(self._cache[cache_key])  # Return copy to prevent modification issues

        if building_category not in self._buildings:
            return None

        building_composition = self._buildings[building_category]
        EBF_RATIO = 0.8
        NOT_OCCUPIED_ROOMS = {"3.03 Meeting Room", "4.02 Staff Room", "4.03 Library", "12.05 Kitchen, Tea Kitchen"}

        # 2. Initialize Accumulators (NumPy for speed)
        # We use 8760-length arrays for schedules
        sched_acc = {
            "occupancy_p_m2": np.zeros(8760),
            "sensible_heat_emission_w_m2": np.zeros(8760),
            "equipment_power_w_m2": np.zeros(8760),
            "equipment_heat_w_m2": np.zeros(8760),
            "lighting_power_w_m2": np.zeros(8760),
            "ventilation_air_m3_h_m2": np.zeros(8760),
            "ventilation_power_w_m2": np.zeros(8760),
        }

        # Accumulate Scalars
        scalars = {
            "u_value_window": 0.0, "u_value_opaque": 0.0, "g_value_glazing": 0.0,
            "g_value_total": 0.0, "heat_storage_capacity": 0.0, "infiltration": 0.0,
            "glass_to_floor_ratio": 0.0, "window_to_gross_facade_ratio": 0.0,
            "temp_cool": 0.0, "temp_heat": 0.0,
            "occupancy_density": 0.0, "sensible_heat_person_w_m2": 0.0,
            "elec_power_equip": 0.0, "proc_sys_power": 0.0,
            "equip_annual_energy": 0.0, "process_annual_energy": 0.0,
            "power_lighting": 0.0, "lighting_annual_energy": 0.0,
            "vent_rate_total": 0.0, "vent_annual_power": 0.0,
            "fan_power": 0.0, "heat_recovery_efficiency": 0.0,
            "dhw_demand_person": 0.0,     "dhw_annual_energy": 0.0,
            "water_annual_volume": 0.0, "total_person_weight": 0.0,
        }

        # 3. Aggregation Loop
        for room_category, ngf_percentage in building_composition.items():
            weight = ngf_percentage / 100.0

            # Helper to get internal data (Your original logic)
            zone_data = self.get_zone_data_internal(room_category, standard)

            ppl = zone_data.get("people", {})
            cal = zone_data.get("calendar", {})
            equip = zone_data.get("equipment", {})
            light = zone_data.get("lighting", {})
            vent = zone_data.get("ventilation", {})
            phys = zone_data.get("building_physics", {})
            dims = zone_data.get("dimensions", {})
            clim = zone_data.get("climate", {})
            wat = zone_data.get("water", {})

            # -- Vectorized Schedule Addition --
            if "schedule_occupancy_annual" in cal and room_category not in NOT_OCCUPIED_ROOMS:
                sched_acc["occupancy_p_m2"] += np.array(cal["schedule_occupancy_annual"]) * ppl.get("occupancy_density",
                                                                                                    0.0) * weight
                sched_acc["sensible_heat_emission_w_m2"] += np.array(cal["schedule_occupancy_heat_annual"]) * weight

            if "schedule_equipment_power_annual" in cal:
                sched_acc["equipment_power_w_m2"] += np.array(cal["schedule_equipment_power_annual"]) * weight
                # Calculate Equipment Heat
                eq_elec = equip.get('electrical_power_equipment', 0)
                eq_proc = equip.get('process_systems_power', 0)
                eq_tot = eq_elec + eq_proc
                eq_heat_factor = equip.get('heat_gain_equipment', 0) / eq_tot if eq_tot > 0 else 0
                sched_acc["equipment_heat_w_m2"] += np.array(
                    cal["schedule_equipment_power_annual"]) * eq_heat_factor * weight

            if "schedule_lighting_power_annual" in cal:
                sched_acc["lighting_power_w_m2"] += np.array(cal["schedule_lighting_power_annual"]) * weight

            if "schedule_ventilation_annual" in cal:
                sched_acc["ventilation_air_m3_h_m2"] += np.array(cal["schedule_ventilation_annual"]) * weight
                sched_acc["ventilation_power_w_m2"] += np.array(cal["schedule_ventilation_power_annual"]) * weight

            # -- Scalar Aggregation --
            scalars["u_value_window"] += phys.get("u_value_window", 0.0) * weight
            scalars["u_value_opaque"] += phys.get("u_value_opaque_components", 0.0) * weight
            scalars["g_value_glazing"] += phys.get("g_value_glazing", 0.0) * weight
            scalars["g_value_total"] += phys.get("g_value_total", 0.0) * weight
            scalars["heat_storage_capacity"] += phys.get("heat_storage_capacity", 0.0) * weight
            scalars["glass_to_floor_ratio"] += dims.get("glass_to_floor_ratio", 0.0) * weight
            scalars["window_to_gross_facade_ratio"] += dims.get("window_to_gross_facade_ratio", 0.0) * weight
            scalars["temp_cool"] += clim.get("design_temperature", {}).get("cooling_case", 0.0) * weight
            scalars["temp_heat"] += clim.get("design_temperature", {}).get("heating_case", 0.0) * weight

            if room_category not in NOT_OCCUPIED_ROOMS:
                scalars["occupancy_density"] += ppl.get("occupancy_density", 0.0) * weight
                scalars["sensible_heat_person_w_m2"] += ppl.get("specific_sensible_heat_emission", 0.0) * weight

            scalars["elec_power_equip"] += equip.get("electrical_power_equipment", 0.0) * weight
            scalars["proc_sys_power"] += equip.get("process_systems_power", 0.0) * weight
            scalars["equip_annual_energy"] += equip.get("equipment_annual_energy", 0.0) * weight
            scalars["process_annual_energy"] += equip.get("process_annual_energy", 0.0) * weight
            scalars["power_lighting"] += light.get("power_lighting", 0.0) * weight
            scalars["lighting_annual_energy"] += light.get("lighting_annual_energy", 0.0) * weight
            scalars["vent_rate_total"] += vent.get("ventilation_rate_total", 0.0) * weight
            scalars["infiltration"] += vent.get("infiltration", 0.0) * weight
            scalars["fan_power"] += vent.get("fan_power", 0.0) * weight
            scalars["heat_recovery_efficiency"] += vent.get("heat_recovery_efficiency", 0.0) * weight
            scalars["vent_annual_power"] += vent.get("ventilation_annual_power", 0.0) * weight

            if wat.get("dhw_demand_per_person_l_d") is not None and ppl.get("occupancy_density", 0.0) > 0:
                p_w = ppl.get("occupancy_density", 0.0) * weight
                scalars["dhw_demand_person"] += wat["dhw_demand_per_person_l_d"] * p_w
                scalars["dhw_annual_energy"] += wat["annual_dhw_energy_kwh_m2_year"] * weight
                scalars["water_annual_volume"] += wat["annual_water_volume_l_m2_year"] * weight
                scalars["total_person_weight"] += p_w


        # 4. Final Calculations
        if scalars["total_person_weight"] > 0:
            avg_dhw = scalars["dhw_demand_person"] / scalars["total_person_weight"]
        else:
            avg_dhw = 0.0


        if scalars["occupancy_density"] > 0:
            avg_area_per_person = (1 / scalars["occupancy_density"]) / EBF_RATIO
        else:
            avg_area_per_person = 0.0

        # Apply EBF Ratio to Schedules
        for k in sched_acc:
            sched_acc[k] *= EBF_RATIO

        # -- CALCULATE TOTALS (Vectorized) --
        # Total Internal Gains = Sensible + Equipment Heat + Lighting
        total_internal_load_w_m2 = (
                sched_acc["sensible_heat_emission_w_m2"] +
                sched_acc["equipment_heat_w_m2"] +
                sched_acc["lighting_power_w_m2"]
        )

        # Total Electricity = Equipment + Lighting + Ventilation
        total_electricity_w_m2 = (
                sched_acc["equipment_power_w_m2"] +
                sched_acc["lighting_power_w_m2"] +
                sched_acc["ventilation_power_w_m2"]
        )

        # 5. CONSTRUCT FINAL JSON-COMPLIANT DICTIONARY
        # This matches your exact structure requirement
        final_output = {
            "inputs": {
                "building_archetype": building_category,
                "standard": standard,
            },
            "dimensions": {
                "window_distribution":
                    {
                        "overall_gross_glazing_ratio": round(scalars["window_to_gross_facade_ratio"], 2),
                        "north": 0.30,  # Defaults kept as per your snippet
                        "south": 0.60,
                        "east": 0.05,
                        "west": 0.05,
                    },
                "average_glass_to_floor_ratio": round(scalars["glass_to_floor_ratio"], 2),
            },
            "building_physics": {
                "u_value_roof_w_m2k": round(scalars["u_value_opaque"], 2),
                "u_value_wall_w_m2k": round(scalars["u_value_opaque"], 2),
                "u_value_floor_w_m2k": round(scalars["u_value_opaque"], 2),
                "u_value_window_w_m2k": round(scalars["u_value_window"], 2),
                "u_value_door_w_m2k": round(scalars["u_value_opaque"], 2),
                "average_u_value_opaque_components_w_m2k": round(scalars["u_value_opaque"], 2),
                "average_g_value_glazing": round(scalars["g_value_glazing"], 2),
                "average_g_value_total": round(scalars["g_value_total"], 2),
                "average_heat_storage_capacity_wh_m2k": round(scalars["heat_storage_capacity"], 1),
            },
            "climate": {
                "average_design_temperature": {
                    "cooling_case_c": round(scalars["temp_cool"], 1),
                    "heating_case_c": round(scalars["temp_heat"], 1),
                }
            },
            "people": {
                "average_area_per_person_m2_p": round(avg_area_per_person, 1),
                "average_sensible_heat_emission_w_m2": round(scalars["sensible_heat_person_w_m2"] * EBF_RATIO, 2),
                "sensible_heat_emission_w_m2": sched_acc["sensible_heat_emission_w_m2"].tolist(),
            },
            "equipment": {
                "average_electrical_power_equipment_w_m2": round(scalars["elec_power_equip"] * EBF_RATIO, 2),
                "average_process_systems_power_w_m2": round(scalars["proc_sys_power"] * EBF_RATIO, 2),
                "equipment_annual_energy_kwh_m2_year": round(scalars["equip_annual_energy"] * EBF_RATIO / 1000, 1),
                "process_annual_energy_kwh_m2_year": round(scalars["process_annual_energy"] * EBF_RATIO / 1000, 1),
                "equipment_power_w_m2": sched_acc["equipment_power_w_m2"].tolist(),
                "equipment_heat_w_m2": sched_acc["equipment_heat_w_m2"].tolist(),
            },
            "lighting": {
                "average_power_lighting_w_m2": round(scalars["power_lighting"] * EBF_RATIO, 2),
                "lighting_annual_energy_kwh_m2_year": round(scalars["lighting_annual_energy"] * EBF_RATIO / 1000, 1),
                "lighting_power_w_m2": sched_acc["lighting_power_w_m2"].tolist(),
            },
            "ventilation": {
                "average_ventilation_rate_total_m3_h_m2": round(scalars["vent_rate_total"] * EBF_RATIO, 2),
                "infiltration_m3_h_m2": round(scalars["infiltration"], 2),
                "average_fan_power_wh_m3h": round(scalars["fan_power"], 2),
                "average_heat_recovery_efficiency": round(scalars["heat_recovery_efficiency"], 2),
                "ventilation_annual_power_kwh_m2_year": round(scalars["vent_annual_power"] * EBF_RATIO / 1000, 1),
                "ventilation_air_m3_h_m2": sched_acc["ventilation_air_m3_h_m2"].tolist(),
                "ventilation_power_w_m2": sched_acc["ventilation_power_w_m2"].tolist(),
            },
            "water": {
                "water": {
                    "average_dhw_demand_per_person_l_d": round(avg_dhw, 1),
                    "annual_dhw_energy_kwh_m2_year": round(scalars["dhw_annual_energy"] * EBF_RATIO, 1),
                    "annual_water_volume_l_m2_year": round(scalars["water_annual_volume"] * EBF_RATIO, 1),
            }
            },
            "total_performance": {
                "total_annual_electricity_kwh_m2_year": round(np.sum(total_electricity_w_m2) / 1000, 1),
                "total_annual_internal_gains_kwh_m2_year": round(np.sum(total_internal_load_w_m2) / 1000, 1),
                "total_internal_load_w_m2": total_internal_load_w_m2.tolist(),
                "total_electricity_w_m2": total_electricity_w_m2.tolist(),
            }
        }

        self._cache[cache_key] = final_output
        return final_output

    def get_zone_data_internal(self, room_category, standard):
        # ... [Your logic helper here] ...
        zone_config = self._zones[room_category]
        merged_data = copy.deepcopy(zone_config.get('base', {}))
        overrides = zone_config.get('overrides', {}).get(standard, {})
        for key, value in overrides.items():
            if isinstance(value, dict) and key in merged_data:
                merged_data[key].update(value)
            else:
                merged_data[key] = value
        return self._process_dependencies(merged_data)


class NumpyEncoder(json.JSONEncoder):
    """
    Custom encoder to convert Numpy data types (float64, ndarray) into
    standard Python types (float, list) that JSON understands.
    """

    def default(self, obj):
        if isinstance(obj, np.integer):
            return int(obj)
        if isinstance(obj, np.floating):
            return float(obj)
        if isinstance(obj, np.ndarray):
            return obj.tolist()
        return super(NumpyEncoder, self).default(obj)


def generate_database():
    """
    Iterates through every building archetype and every standard,
    calculates the physics/schedules, and saves to a dictionary.
    """
    provider = ZoneDataProvider()

    # The container for our full database
    full_database = {}

    # 1. Get all Building Categories (e.g., "I.1 MFH", "III Büro")
    archetypes = list(BUILDINGS.keys())

    # 2. Get all Standards
    standards = ['Existing', 'Standard', 'Target']

    print(f"Starting generation for {len(archetypes)} archetypes x {len(standards)} standards...")

    for archetype in archetypes:
        full_database[archetype] = {}

        for standard in standards:
            print(f"Processing: {archetype} - {standard}")

            try:
                # This calls your complex logic and returns the calculated dictionary
                # containing the 8760 arrays and aggregated physics.
                data = provider.get_building_data_cached(archetype, standard)

                if data:
                    full_database[archetype][standard] = data
                else:
                    print(f"  Warning: No data returned for {archetype} - {standard}")

            except Exception as e:
                print(f"  Error processing {archetype} - {standard}: {str(e)}")

    # 3. Save to JSON file
    output_filename = "sia_2024_database.json"
    print(f"\nWriting database to {output_filename}...")

    with open(output_filename, "w", encoding='utf-8') as f:
        # indent=2 makes it human-readable. remove it for smaller file size.
        json.dump(full_database, f, cls=NumpyEncoder, indent=2, ensure_ascii=False)

    print("Done! Database generated.")


if __name__ == "__main__":
    generate_database()


    # # 1. Inputs (List Handling)
    # if not isinstance(sia_outputs, list): sia_outputs = [sia_outputs]
    # if not isinstance(years, list): years = [years]
    #
    # # 2. DataFrame Setup for unique detection
    # df_input = pd.DataFrame({
    #     'archetype': sia_outputs,
    #     'year': years
    # })
    #
    #
    # def get_standard(year):
    #     if year < 1980: return 'Existing'
    #     if year < 2020: return 'Standard'
    #     return 'Target'
    #
    #
    # df_input['standard'] = df_input['year'].apply(get_standard)
    #
    # # 3. Processing
    # provider = ZoneDataProvider()
    # unique_combos = df_input[['archetype', 'standard']].drop_duplicates()
    #
    # # Pre-calculate unique results
    # combo_results = {}
    # for _, row in unique_combos.iterrows():
    #     try:
    #         res = provider.get_building_data_cached(row['archetype'], row['standard'])
    #         combo_results[(row['archetype'], row['standard'])] = res
    #     except Exception as e:
    #         combo_results[(row['archetype'], row['standard'])] = {}
    #
    # # 4. Map back (Creating list of Dicts)
    # final_data_list = []
    # for _, row in df_input.iterrows():
    #     key = (row['archetype'], row['standard'])
    #     # Deepcopy to ensure independent objects if downstream modifies them
    #     final_data_list.append(copy.deepcopy(combo_results.get(key, {})))
    #
    # # 5. Output
    # # Convert list of dicts to a DataFrame
    # # This creates a DataFrame where columns are 'building_physics', 'people', etc.
    # # and the values are the dictionaries themselves.
    #
    # result_df = pd.DataFrame(final_data_list)
    #
    # # Wrap in list for Grasshopper output
    # processed_results = [result_df]

