"""Traceable materials and boundary-condition input-table registry for ISO 52016-1.

This module implements selected input-table metadata from ISO 52016-1 Clause 6.3.4
and 6.3.5 as package data. It does not calculate material properties, climatic
preprocessing, technical-system outputs, schedules, or national-choice defaults.
"""

from __future__ import annotations

from dataclasses import dataclass


@dataclass(frozen=True)
class MaterialBoundaryInputField:
    """
    Summary:
        Input-field data structure for ISO 52016-1 thermophysical, operating, and boundary-condition input tables.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3.4 and 6.3.5
        Table/Equation: Tables 13, 14, 15, 16, 17, 18, and 19
        Audit ID: ISO52016_TBL_13 to ISO52016_TBL_19

    Fields:
        key:
            Type: str
            Unit: dimensionless identifier
            Meaning: Stable package key for the input datum.
            Required: yes
            Default: none
            Valid range: Unique within its table number.
        table_number:
            Type: str
            Unit: table identifier
            Meaning: ISO 52016-1 table number.
            Required: yes
            Default: none
            Valid range: 13, 14, 15, 16, 17, 18, or 19.
        clause:
            Type: str
            Unit: clause identifier
            Meaning: ISO 52016-1 clause where the table is specified.
            Required: yes
            Default: none
            Valid range: 6.3.4 or 6.3.5.
        symbol:
            Type: str
            Unit: standard symbol or identifier
            Meaning: Normalized symbol or identifier for the input datum.
            Required: yes
            Default: none
            Valid range: Short symbolic text; n/a when the source row has no symbol.
        unit:
            Type: str
            Unit: unit text
            Meaning: Physical unit or n/a for categorical data.
            Required: yes
            Default: none
            Valid range: Normalized unit text.
        calculation_methods:
            Type: tuple[str, ...]
            Unit: dimensionless method labels
            Meaning: Applicable method labels, e.g. H, M, or H+M.
            Required: yes
            Default: none
            Valid range: tuple containing H, M, or H+M.
        topic:
            Type: str
            Unit: text
            Meaning: Short normalized topic group.
            Required: yes
            Default: none
            Valid range: Non-empty text.
        source_origin:
            Type: str
            Unit: source reference text
            Meaning: Source category or EPB module reference indicated by the input table.
            Required: yes
            Default: none
            Valid range: Non-empty text, including Local, default table, or EPB module reference.
        varies_over_time:
            Type: bool
            Unit: boolean
            Meaning: Whether the source table marks the datum as time-varying.
            Required: yes
            Default: none
            Valid range: True or False.
        short_description:
            Type: str
            Unit: text
            Meaning: Short copyright-safe description of the input datum.
            Required: yes
            Default: none
            Valid range: Non-empty text.
        audit_id:
            Type: str
            Unit: audit identifier
            Meaning: Traceability identifier for the table inventory row.
            Required: yes
            Default: none
            Valid range: Existing table inventory audit id.

    Validation:
        - Table existence, lookup behavior, and selected value consistency are checked in tests/test_materials_boundary_conditions.py.
        - The dataclass is immutable to prevent accidental runtime mutation of audited table metadata.

    Used by:
        - standard_core.materials_boundary_conditions.get_material_boundary_input_fields
        - standard_core.materials_boundary_conditions.get_material_boundary_input_field
        - standard_core.materials_boundary_conditions.list_material_boundary_input_tables
    """

    key: str
    table_number: str
    clause: str
    symbol: str
    unit: str
    calculation_methods: tuple[str, ...]
    topic: str
    source_origin: str
    varies_over_time: bool
    short_description: str
    audit_id: str


def _field(
    key: str,
    table_number: str,
    clause: str,
    symbol: str,
    unit: str,
    methods: str,
    topic: str,
    origin: str,
    varies: bool,
    desc: str,
) -> MaterialBoundaryInputField:
    return MaterialBoundaryInputField(
        key=key,
        table_number=table_number,
        clause=clause,
        symbol=symbol,
        unit=unit,
        calculation_methods=tuple(part.strip() for part in methods.split("+") if part.strip()),
        topic=topic,
        source_origin=origin,
        varies_over_time=varies,
        short_description=desc,
        audit_id=f"ISO52016_TBL_{table_number}",
    )


_MATERIAL_BOUNDARY_INPUT_TABLES: dict[str, list[MaterialBoundaryInputField]] = {
    "13": [
        _field("air_furniture_areal_heat_capacity", "13", "6.3.4", "kappa_m_int", "J/(m2*K)", "H", "thermal_zone", "Local or Table A.17", False, "Areal thermal capacity of air and furniture per thermally conditioned zone."),
        _field("internal_heat_capacity_class", "13", "6.3.4", "n/a", "identifier", "M", "thermal_zone", "Local", False, "Internal heat-capacity class for a thermally conditioned zone."),
    ],
    "14": [
        _field("opaque_element_thermal_resistance", "14", "6.3.4", "R_c_k", "(m2*K)/W", "H", "building_element", "M2-5.1", False, "Thermal resistance per opaque building element."),
        _field("ground_contact_effective_thermal_resistance", "14", "6.3.4", "R_c_fl_eff_k", "(m2*K)/W", "H", "ground_element", "M2-5.1", False, "Effective thermal resistance for a ground-contact element including ground effect."),
        _field("ground_layer_thermal_resistance", "14", "6.3.4", "R_gr_k", "(m2*K)/W", "H", "ground_element", "M2-5.1", False, "Thermal resistance of a 0.5 m ground layer."),
        _field("ground_layer_areal_heat_capacity", "14", "6.3.4", "kappa_gr_k", "J/(m2*K)", "H", "ground_element", "M2-5.1", False, "Thermal capacity of a 0.5 m ground layer."),
        _field("virtual_ground_layer_thermal_resistance", "14", "6.3.4", "R_gr_vi_k", "(m2*K)/W", "H", "ground_element", "M2-5.1", False, "Thermal resistance of a virtual ground layer."),
        _field("virtual_ground_temperature_monthly", "14", "6.3.4", "theta_gr_vi_k_m", "degC", "H", "ground_element", "M2-5.1", False, "Virtual ground temperature per month for a ground-contact element."),
        _field("internal_convective_heat_transfer_coefficient", "14", "6.3.4", "h_ci_k", "W/(m2*K)", "H", "surface_coefficient", "M2-5.1", False, "Internal convective heat-transfer coefficient per construction element."),
        _field("internal_long_wave_radiative_coefficient", "14", "6.3.4", "h_ri_k", "W/(m2*K)", "H", "surface_coefficient", "M2-5.1", False, "Internal long-wave radiative heat-transfer coefficient per construction element."),
        _field("mass_distribution_class", "14", "6.3.4", "n/a", "identifier", "H", "building_element", "Local", False, "Class for distribution of thermal mass in an opaque element."),
        _field("areal_heat_capacity_class_opaque_element", "14", "6.3.4", "n/a", "identifier", "H", "building_element", "Local", False, "Class for areal heat capacity per opaque element."),
        _field("opaque_element_thermal_transmittance", "14", "6.3.4", "U_c_op_k", "W/(m2*K)", "M", "building_element", "M2-5.1", False, "Thermal transmittance per opaque element."),
        _field("monthly_ground_transmission_coefficient", "14", "6.3.4", "H_gr_an_ztc_m", "W/K", "M", "ground_element", "M2-5.1", True, "Monthly ground transmission heat-transfer coefficient based on annual temperature difference."),
        _field("adjusted_ground_coefficient_heating", "14", "6.3.4", "H_gr_H_adj_ztc", "W/K", "M", "ground_element", "M2-5.1", False, "Average adjusted ground heat-transfer coefficient for heating season."),
        _field("adjusted_ground_coefficient_cooling", "14", "6.3.4", "H_gr_C_adj_ztc", "W/K", "M", "ground_element", "M2-5.1", False, "Average adjusted ground heat-transfer coefficient for cooling season."),
        _field("construction_element_area", "14", "6.3.4", "A_el_k", "m2", "H+M", "building_element", "M2-5.1", False, "Area per construction element or projected area for protruded components."),
        _field("external_convective_heat_transfer_coefficient", "14", "6.3.4", "h_ce_k", "W/(m2*K)", "H+M", "surface_coefficient", "M2-5.1", False, "External convective heat-transfer coefficient per construction element."),
        _field("external_long_wave_radiative_coefficient", "14", "6.3.4", "h_re_k", "W/(m2*K)", "H+M", "surface_coefficient", "M2-5.1", False, "External long-wave radiative heat-transfer coefficient per construction element."),
        _field("window_thermal_transmittance", "14", "6.3.4", "U_w_k", "W/(m2*K)", "H+M", "transparent_element", "M2-5.1", False, "Thermal transmittance per window."),
        _field("window_closed_shutter_thermal_transmittance", "14", "6.3.4", "U_wsht_k", "W/(m2*K)", "H+M", "transparent_element", "M2-5.1", False, "Thermal transmittance per window with closed shutter."),
        _field("door_thermal_transmittance", "14", "6.3.4", "U_d_k", "W/(m2*K)", "H+M", "building_element", "M2-5.1", False, "Thermal transmittance per door."),
        _field("curtain_wall_thermal_transmittance", "14", "6.3.4", "U_cw_k", "W/(m2*K)", "H+M", "curtain_wall", "M2-5.1", False, "Thermal transmittance per curtain wall."),
        _field("window_glazed_area", "14", "6.3.4", "A_gl_k", "m2", "H+M", "transparent_element", "M2-5.1", False, "Glazed area per window element."),
        _field("linear_thermal_bridge_transmittance", "14", "6.3.4", "Psi_tb_k", "W/(m*K)", "H+M", "thermal_bridge", "M2-5.1", False, "Linear thermal transmittance per linear thermal bridge."),
        _field("linear_thermal_bridge_length", "14", "6.3.4", "l_tb_k", "m", "H+M", "thermal_bridge", "M2-5.1", False, "Length per linear thermal bridge."),
        _field("thermal_bridge_zone_coefficient", "14", "6.3.4", "H_tr_tb_zt", "W/K", "H+M", "thermal_bridge", "M2-5.1", True, "Overall heat-transfer coefficient for thermal bridges per thermal zone."),
        _field("conditioned_to_unconditioned_heat_transfer", "14", "6.3.4", "H_ztc_j_ztu_m", "W/K", "H+M", "unconditioned_zone", "M2-5.1", True, "Heat-transfer coefficient between conditioned and unconditioned zone per month."),
        _field("unconditioned_to_external_heat_transfer", "14", "6.3.4", "H_ztu_e_m", "W/K", "H+M", "unconditioned_zone", "M2-5.1", True, "Heat-transfer coefficient between unconditioned zone and external environment per month."),
        _field("unconditioned_to_external_transmission", "14", "6.3.4", "H_tr_ztu_e_m", "W/K", "H+M", "unconditioned_zone", "M2-5.1", True, "Transmission component of heat-transfer coefficient from unconditioned zone to external environment."),
        _field("external_element_tilt_angle", "14", "6.3.4", "beta_ic_k", "deg", "H+M", "orientation", "Local", False, "Tilt angle per external building element from horizontal."),
        _field("external_element_orientation_angle", "14", "6.3.4", "gamma_ic_k", "deg", "H+M", "orientation", "Local", False, "Geographical azimuth angle of the inclined surface normal."),
        _field("opaque_external_solar_absorption_class", "14", "6.3.4", "a_sol_k", "dimensionless", "H+M", "solar_property", "Local or Table A.15/A.29", False, "Solar absorption coefficient class for opaque external surface."),
        _field("non_scattering_glazing_g_value_normal", "14", "6.3.4", "g_gl_n_k", "dimensionless", "H+M", "transparent_element", "M2-8", False, "Total solar energy transmittance at normal incidence for non-scattering glazing."),
        _field("scattering_glazing_g_value", "14", "6.3.4", "g_gl_x_k", "dimensionless", "H+M", "transparent_element", "M2-8/ISO15099", False, "Total solar energy transmittance for scattering glazing or blinds."),
        _field("shaded_glazing_g_value", "14", "6.3.4", "g_gl_sh_k", "dimensionless", "H+M", "transparent_element", "ISO52022-3/ISO15099", False, "Total solar energy transmittance including solar protection device."),
        _field("interzone_transmission_heat_transfer", "14", "6.3.4", "H_tr_zy", "W/K", "H+M", "thermal_coupling", "M2-2", False, "Transmission heat-transfer coefficient between thermally coupled zones."),
        _field("interzone_ventilation_heat_transfer_z_to_y", "14", "6.3.4", "H_ve_z_to_y", "W/K", "H+M", "thermal_coupling", "M2-2", False, "Ventilation heat-transfer coefficient from zone z to zone y."),
        _field("interzone_ventilation_heat_transfer_y_to_z", "14", "6.3.4", "H_ve_y_to_z", "W/K", "H+M", "thermal_coupling", "M2-2", False, "Ventilation heat-transfer coefficient from zone y to zone z."),
        _field("dynamic_element_u_value_by_state", "14", "6.3.4", "U_dyn_k_i", "W/(m2*K)", "H+M", "dynamic_transparent_element", "M2-5/Annex G", True, "Thermal transmittance per dynamic window or facade state."),
        _field("dynamic_element_g_value_by_state", "14", "6.3.4", "g_dyn_k_i", "dimensionless", "H+M", "dynamic_transparent_element", "M2-8/Annex G", True, "Total solar energy transmittance per dynamic window or facade state."),
        _field("dynamic_element_solar_transmittance_by_state", "14", "6.3.4", "tau_sol_dyn_k_i", "dimensionless", "H+M", "dynamic_transparent_element", "M2-8/Annex G", True, "Solar transmittance per dynamic window or facade state."),
        _field("dynamic_element_visual_transmittance_by_state", "14", "6.3.4", "tau_vis_dyn_k_i", "dimensionless", "H+M", "dynamic_transparent_element", "M2-8/Annex G", True, "Visual transmittance per dynamic window or facade state."),
    ],
    "15": [
        _field("weather_station_latitude", "15", "6.3.4", "phi_w", "deg", "M", "solar_shading", "M1-13", False, "Latitude of the weather station."),
        _field("shaded_surface_base_height", "15", "6.3.4", "H0_ic_k", "m", "H+M", "solar_shading", "Local", False, "Base height of shaded surface from ground level."),
        _field("shaded_surface_height", "15", "6.3.4", "H_ic_k", "m", "H+M", "solar_shading", "Local", False, "Height of shaded surface or vertical projection if tilted."),
        _field("shaded_surface_width", "15", "6.3.4", "W_ic_k", "m", "H+M", "solar_shading", "Local", False, "Width of shaded surface."),
        _field("shaded_surface_tilt_angle", "15", "6.3.4", "beta_ic_k", "deg", "H+M", "solar_shading", "Local", False, "Tilt angle per external building element."),
        _field("shaded_surface_orientation_angle", "15", "6.3.4", "gamma_ic_k", "deg", "H+M", "solar_shading", "Local", False, "Orientation angle per external building element."),
        _field("simple_overhang_depth", "15", "6.3.4", "D_k_ovh_q", "m", "H+M", "solar_shading", "Local", False, "Depth of a simple overhang or similar shading object."),
        _field("simple_overhang_vertical_distance", "15", "6.3.4", "L_k_ovh_q", "m", "H+M", "solar_shading", "Local", False, "Vertical distance between facade edge and simple overhang."),
        _field("right_side_fin_depth", "15", "6.3.4", "D_k_finr_r", "m", "H+M", "solar_shading", "Local", False, "Depth of a right side fin."),
        _field("right_side_fin_distance", "15", "6.3.4", "L_k_finr_r", "m", "H+M", "solar_shading", "Local", False, "Horizontal distance between facade edge and right side fin."),
        _field("left_side_fin_depth", "15", "6.3.4", "D_k_finl_l", "m", "H+M", "solar_shading", "Local", False, "Depth of a left side fin."),
        _field("left_side_fin_distance", "15", "6.3.4", "L_k_finl_l", "m", "H+M", "solar_shading", "Local", False, "Horizontal distance between facade edge and left side fin."),
        _field("skyline_obstacle_height", "15", "6.3.4", "H_k_obst_p_i", "m", "H+M", "solar_shading", "Local", False, "Height from ground level per skyline obstacle."),
        _field("skyline_obstacle_distance", "15", "6.3.4", "L_k_obst_p_i", "m", "H+M", "solar_shading", "Local", False, "Horizontal distance between shaded surface and skyline obstacle."),
        _field("skyline_overhang_lowest_height", "15", "6.3.4", "H_k_ovh_q_i", "m", "H+M", "solar_shading", "Local", False, "Lowest height from ground level per skyline overhang."),
        _field("skyline_overhang_distance", "15", "6.3.4", "L_k_ovh_q_i", "m", "H+M", "solar_shading", "Local", False, "Horizontal distance between shaded surface and skyline overhang."),
        _field("skyline_segment_upper_azimuth", "15", "6.3.4", "gamma_sh_obst_max_i", "deg", "H+M", "solar_shading", "Local", False, "Upper boundary geographical azimuth angle of a skyline segment."),
    ],
    "16": [
        _field("hourly_heating_setpoint", "16", "6.3.5", "theta_int_set_H_ztc_t", "degC", "H", "conditions_of_use", "M1-6", True, "Heating temperature set-point per thermally conditioned zone and hour."),
        _field("hourly_cooling_setpoint", "16", "6.3.5", "theta_int_set_C_ztc_t", "degC", "H", "conditions_of_use", "M1-6", True, "Cooling temperature set-point per thermally conditioned zone and hour."),
        _field("available_heating_power", "16", "6.3.5", "Phi_H_avail_ztc_t", "W", "H", "technical_system", "M3-1", True, "Available heating power per thermally conditioned zone and hour."),
        _field("available_cooling_power", "16", "6.3.5", "Phi_C_avail_ztc_t", "W", "H", "technical_system", "M4-1", True, "Available cooling power per thermally conditioned zone and hour."),
        _field("heating_system_convective_fraction", "16", "6.3.5", "f_H_c_ztc", "dimensionless", "H", "technical_system", "M3-5 or Table A.11", False, "Convective fraction of heating system per thermally conditioned zone."),
        _field("cooling_system_convective_fraction", "16", "6.3.5", "f_C_c_ztc", "dimensionless", "H", "technical_system", "M4-5 or Table A.11", False, "Convective fraction of cooling system per thermally conditioned zone."),
        _field("hourly_humidification_relative_humidity_setpoint", "16", "6.3.5", "phi_int_set_HU_ztc_t", "%", "H", "conditions_of_use", "M1-6", True, "Relative humidity set-point for humidification per hour."),
        _field("hourly_dehumidification_relative_humidity_setpoint", "16", "6.3.5", "phi_int_set_DHU_ztc_t", "%", "H", "conditions_of_use", "M1-6", True, "Relative humidity set-point for dehumidification per hour."),
        _field("hourly_airflow_entering_zone", "16", "6.3.5", "q_V_k_t", "m3/s", "H", "ventilation", "M5-5", True, "Volume flow rate for each air-flow element entering a thermal zone."),
        _field("hourly_supply_temperature", "16", "6.3.5", "theta_sup_k_t", "degC", "H", "ventilation", "M5-5", True, "Supply temperature for each ventilation-system air-flow element."),
        _field("hourly_supply_air_moisture_content", "16", "6.3.5", "x_a_sup_k_t", "kg/kg dry air", "H", "ventilation", "M5-5", True, "Supply air moisture content for air-flow element entering a thermal zone."),
        _field("hourly_central_supply_moisture_content", "16", "6.3.5", "x_a_sup_ss_zt_t", "kg/kg dry air", "H", "humidification", "M5-6", True, "System-specific moisture content of mechanical supply air for central humidity control."),
        _field("hourly_local_humidification_moisture_supply", "16", "6.3.5", "G_HU_ss_ztc_t", "kg/s", "H", "humidification", "M6-5", True, "Local-system moisture supply for humidification."),
        _field("hourly_local_dehumidification_moisture_removal", "16", "6.3.5", "G_DHU_ss_ztc_t", "kg/s", "H", "dehumidification", "M7-5", True, "Local-system moisture removal for dehumidification."),
        _field("monthly_normal_heating_setpoint", "16", "6.3.5", "theta_int_set_H_ztc", "degC", "M", "conditions_of_use", "M1-6", False, "Normal heating temperature set-point for monthly method."),
        _field("monthly_reduced_heating_setpoint", "16", "6.3.5", "theta_int_set_H_low_ztc", "degC", "M", "conditions_of_use", "M1-6", False, "Reduced heating set-point for monthly method."),
        _field("monthly_reduced_heating_duration", "16", "6.3.5", "Delta_t_H_red_y_ztc", "h", "M", "conditions_of_use", "M1-6", False, "Duration of reduced heating set-point period."),
        _field("monthly_reduced_heating_repetitions", "16", "6.3.5", "n_rep_H_red_y_ztc", "dimensionless", "M", "conditions_of_use", "M1-6", False, "Number of weekly repetitions of heating reduction period."),
        _field("monthly_normal_cooling_setpoint", "16", "6.3.5", "theta_int_set_C_ztc", "degC", "M", "conditions_of_use", "M1-6", False, "Normal cooling temperature set-point for monthly method."),
        _field("monthly_weekend_cooling_reduction_hours", "16", "6.3.5", "Delta_t_C_red_wknd_ztc", "h", "M", "conditions_of_use", "M1-6", False, "Weekend hours with reduced cooling set-point or interruption."),
        _field("monthly_unoccupied_fraction", "16", "6.3.5", "f_H_C_nocc_ztc_m", "dimensionless", "M", "conditions_of_use", "Local", True, "Fraction of the month that is an unoccupied heating/cooling period."),
        _field("monthly_airflow_for_heating_cooling", "16", "6.3.5", "q_V_k_H_C_m", "m3/s", "M", "ventilation", "M5-5", True, "Monthly time-average airflow rate entering the thermal zone."),
        _field("monthly_mean_supply_temperature", "16", "6.3.5", "theta_sup_k_H_C_m", "degC", "M", "ventilation", "M5-2", True, "Monthly mean supply temperature for an air-flow element."),
        _field("monthly_dehumidification_fraction_for_cooling", "16", "6.3.5", "f_DHU_C_ss", "dimensionless", "M", "dehumidification", "M7-5", False, "Fraction of sensible energy need added for dehumidification per cooling-system type."),
    ],
    "17": [
        _field("hourly_external_air_temperature", "17", "6.3.5", "theta_e_a_t", "degC", "H", "climate", "M1-13", True, "External air temperature for each hour."),
        _field("hourly_external_air_moisture_content", "17", "6.3.5", "x_a_e_t", "kg/kg dry air", "H", "climate", "M1-13", True, "Moisture content or mixing ratio of external air per hour."),
        _field("hourly_direct_solar_irradiance_per_element", "17", "6.3.5", "I_sol_dir_tot_k_t", "W/m2", "H", "climate", "M1-13", True, "Direct solar irradiance component per building element and hour."),
        _field("hourly_diffuse_solar_irradiance_per_element", "17", "6.3.5", "I_sol_dif_tot_k_t", "W/m2", "H", "climate", "M1-13", True, "Diffuse solar irradiance component per building element and hour."),
        _field("hourly_solar_altitude_angle", "17", "6.3.5", "alpha_sol_t", "deg", "H", "climate", "M1-13", True, "Solar altitude angle from horizontal per hour."),
        _field("hourly_solar_azimuth_angle", "17", "6.3.5", "phi_sol_t", "deg", "H", "climate", "M1-13", True, "Solar azimuth angle per hour using the standard convention."),
        _field("monthly_duration", "17", "6.3.5", "Delta_t_m", "h", "M", "climate", "M1-13", True, "Duration per month."),
        _field("monthly_mean_external_air_temperature", "17", "6.3.5", "theta_e_a_m", "degC", "M", "climate", "M1-13", True, "Monthly mean external air temperature."),
        _field("annual_mean_external_air_temperature", "17", "6.3.5", "theta_e_a_an", "degC", "M", "climate", "M1-13", False, "Annual mean external air temperature."),
        _field("monthly_total_solar_irradiation_per_element", "17", "6.3.5", "H_sol_k_m", "kWh/m2", "M", "climate", "M1-13", True, "Total solar irradiation per building element and month."),
    ],
    "18": [
        _field("hourly_specific_occupant_heat_flow", "18", "6.3.5", "q_int_oc_zt_t", "W/m2", "H", "internal_gains", "M1-6", True, "Specific internal heat flow rate due to occupants."),
        _field("hourly_specific_appliance_heat_flow", "18", "6.3.5", "q_int_A_zt_t", "W/m2", "H", "internal_gains", "M1-6", True, "Specific internal heat flow rate due to appliances."),
        _field("hourly_specific_lighting_heat_flow", "18", "6.3.5", "q_int_L_zt_t", "W/m2", "H", "internal_gains", "M9-1", True, "Specific internal heat flow rate due to lighting."),
        _field("hourly_specific_hot_water_heat_flow", "18", "6.3.5", "q_int_WA_zt_t", "W/m2", "H", "internal_gains", "M3-1 and M8-1", True, "Specific internal heat flow due to hot and mains water and sewage systems."),
        _field("hourly_specific_hvac_heat_flow", "18", "6.3.5", "q_int_HVAC_zt_t", "W/m2", "H", "internal_gains", "M3-1/M4-1/M5-1", True, "Specific internal heat flow rate due to HVAC recoverable losses."),
        _field("hourly_specific_process_heat_flow", "18", "6.3.5", "q_int_proc_zt_t", "W/m2", "H", "internal_gains", "M1-6", True, "Specific internal heat flow due to processes and goods."),
        _field("hourly_zone_moisture_production", "18", "6.3.5", "G_int_ztc_t", "kg/s", "H", "moisture", "M1-6", True, "Moisture production in the zone per hour."),
        _field("monthly_specific_occupant_heat_gain", "18", "6.3.5", "Q_H_C_spec_int_oc_zt_m", "W/m2", "M", "internal_gains", "M1-6", True, "Specific internal heat gain due to occupants for monthly heating/cooling."),
        _field("monthly_specific_appliance_heat_gain", "18", "6.3.5", "Q_H_C_spec_int_A_zt_m", "W/m2", "M", "internal_gains", "M1-6", True, "Specific internal heat gain due to appliances for monthly heating/cooling."),
        _field("monthly_specific_lighting_heat_gain", "18", "6.3.5", "Q_H_C_spec_int_L_zt_m", "W/m2", "M", "internal_gains", "M9-1", True, "Specific internal heat gain due to lighting for monthly heating/cooling."),
        _field("monthly_specific_hot_water_heat_gain", "18", "6.3.5", "Q_H_C_spec_int_WA_zt_m", "W/m2", "M", "internal_gains", "M3-1 and M8-1", True, "Specific internal heat gain due to hot and mains water/sewage systems."),
        _field("monthly_specific_hvac_heat_gain", "18", "6.3.5", "Q_H_C_spec_int_HVAC_zt_m", "W/m2", "M", "internal_gains", "M3-1/M4-1/M5-1", True, "Specific internal heat gain due to HVAC recoverable losses."),
        _field("monthly_specific_process_heat_gain", "18", "6.3.5", "Q_H_C_spec_int_proc_zt_m", "W/m2", "M", "internal_gains", "M1-6", True, "Specific internal heat gain due to processes and goods."),
    ],
    "19": [
        _field("shutter_switching_criteria", "19", "6.3.5", "n/a", "criterion", "H", "dynamic_element_control", "M1-6/M10-1 or Table A.23", True, "Criteria for switching of shutters."),
        _field("solar_blind_switching_criteria", "19", "6.3.5", "n/a", "criterion", "H", "dynamic_element_control", "M1-6/M10-1 or Table A.24", True, "Criteria for switching of solar blinds."),
    ],
}

_ALLOWED_TABLE_NUMBERS = frozenset(_MATERIAL_BOUNDARY_INPUT_TABLES)


def list_material_boundary_input_tables() -> dict[str, list[MaterialBoundaryInputField]]:
    """
    Summary:
        Return the implemented material, thermophysical, operating, and boundary-condition input table registry.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3.4 and 6.3.5
        Annex: None
        Equation/Table: Tables 13, 14, 15, 16, 17, 18, and 19
        Audit ID: ISO52016_TBL_13 to ISO52016_TBL_19
        Normative status: normative

    Mathematical form:
        Data lookup only; no thermal equation is evaluated.

    Parameters:
        None:
            Type: none
            Unit: none
            Meaning: This function has no input parameters.
            Valid range: not applicable
            Source: not applicable

    Returns:
        Type: dict[str, list[MaterialBoundaryInputField]]
        Unit: mixed units documented per field
        Meaning: Mapping from table number to immutable field definitions.

    Assumptions:
        - Descriptions are short normalized metadata and do not reproduce full standard text.
        - External EPB modules remain external references unless implemented elsewhere in the package.

    Sign convention:
        - Not applicable; this function returns input metadata, not heat flows.

    Unit convention:
        - Unit strings are normalized textual representations.
        - No unit conversion is performed.

    Applicability:
        - Valid for schema design, input auditing, and model precheck documentation for ISO 52016-1.

    Limitations:
        - This registry does not calculate values for the listed fields.
        - National/default choices are not applied silently.

    Raises:
        None: This function does not raise under normal operation.

    Examples:
        >>> tables = list_material_boundary_input_tables()
        >>> "17" in tables
        True

    Tests:
        Unit tests:
            - tests/test_materials_boundary_conditions.py::test_material_boundary_tables_exist
        Validation cases:
            - none_in_v0_28

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return {number: list(fields) for number, fields in _MATERIAL_BOUNDARY_INPUT_TABLES.items()}


def get_material_boundary_input_fields(table_number: int | str) -> list[MaterialBoundaryInputField]:
    """
    Summary:
        Return all implemented input-field definitions for one ISO 52016-1 material or boundary-condition table.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3.4 and 6.3.5
        Annex: None
        Equation/Table: Tables 13, 14, 15, 16, 17, 18, and 19
        Audit ID: ISO52016_TBL_13 to ISO52016_TBL_19
        Normative status: normative

    Mathematical form:
        fields = MATERIAL_BOUNDARY_INPUT_TABLES[str(table_number)]

    Parameters:
        table_number:
            Type: int | str
            Unit: table identifier
            Meaning: Table number to retrieve.
            Valid range: 13, 14, 15, 16, 17, 18, or 19.
            Source: caller/audit inventory

    Returns:
        Type: list[MaterialBoundaryInputField]
        Unit: mixed units documented per returned field
        Meaning: Field definitions for the requested input table.

    Assumptions:
        - The table number refers to one of the implemented Clause 6.3.4/6.3.5 input tables.
        - The returned list is a copy and may be inspected without mutating package data.

    Sign convention:
        - Not applicable; this function returns metadata only.

    Unit convention:
        - Unit metadata is returned as normalized text.
        - No unit conversion is performed.

    Applicability:
        - Valid for input-interface construction and audit checks for ISO 52016-1 package data.

    Limitations:
        - Field values are not computed or validated against numerical ranges by this function.

    Raises:
        KeyError: If table_number is not one of the implemented table numbers.

    Examples:
        >>> get_material_boundary_input_fields(13)[0].table_number
        '13'

    Tests:
        Unit tests:
            - tests/test_materials_boundary_conditions.py::test_material_boundary_table_lookup
        Validation cases:
            - none_in_v0_28

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    number = str(table_number)
    if number not in _ALLOWED_TABLE_NUMBERS:
        raise KeyError(f"Unsupported ISO 52016-1 material/boundary input table: {table_number!r}")
    return list(_MATERIAL_BOUNDARY_INPUT_TABLES[number])


def get_material_boundary_input_field(table_number: int | str, key: str) -> MaterialBoundaryInputField:
    """
    Summary:
        Return one implemented material or boundary-condition input-field definition by table number and key.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3.4 and 6.3.5
        Annex: None
        Equation/Table: Tables 13, 14, 15, 16, 17, 18, and 19
        Audit ID: ISO52016_TBL_13 to ISO52016_TBL_19
        Normative status: normative

    Mathematical form:
        field = first(field for field in table if field.key == key)

    Parameters:
        table_number:
            Type: int | str
            Unit: table identifier
            Meaning: Table number containing the requested field.
            Valid range: 13, 14, 15, 16, 17, 18, or 19.
            Source: caller/audit inventory
        key:
            Type: str
            Unit: dimensionless identifier
            Meaning: Stable package key of the requested field.
            Valid range: One key returned by get_material_boundary_input_fields(table_number).
            Source: package table registry

    Returns:
        Type: MaterialBoundaryInputField
        Unit: mixed units documented in returned field.unit
        Meaning: One input-field definition with traceability metadata.

    Assumptions:
        - Field keys are unique within each table registry.
        - Unknown keys are rejected rather than guessed.

    Sign convention:
        - Not applicable; this function returns metadata only.

    Unit convention:
        - Unit metadata is returned as normalized text.
        - No unit conversion is performed.

    Applicability:
        - Valid for resolving one input key during schema generation, runner checks, or audit reporting.

    Limitations:
        - Does not compute or infer the field value.

    Raises:
        KeyError: If table_number or key is unsupported.

    Examples:
        >>> get_material_boundary_input_field(17, "monthly_duration").unit
        'h'

    Tests:
        Unit tests:
            - tests/test_materials_boundary_conditions.py::test_material_boundary_field_lookup
        Validation cases:
            - none_in_v0_28

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    for field in get_material_boundary_input_fields(table_number):
        if field.key == key:
            return field
    allowed = ", ".join(field.key for field in get_material_boundary_input_fields(table_number))
    raise KeyError(f"Unknown field key {key!r} for ISO 52016-1 Table {table_number}. Allowed keys: {allowed}")


def summarize_material_boundary_condition_input_tables() -> dict[str, object]:
    """
    Summary:
        Summarize implemented materials, thermophysical, operating, and boundary-condition input table metadata.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3.4 and 6.3.5
        Annex: None
        Equation/Table: Tables 13, 14, 15, 16, 17, 18, and 19
        Audit ID: ISO52016_TBL_13 to ISO52016_TBL_19
        Normative status: normative

    Mathematical form:
        summary = counts_by_table + counts_by_method + external_origin_markers

    Parameters:
        None:
            Type: none
            Unit: none
            Meaning: This function has no input parameters.
            Valid range: not applicable
            Source: not applicable

    Returns:
        Type: dict[str, object]
        Unit: dimensionless summary data
        Meaning: Summary of implemented input-table metadata and external dependencies.

    Assumptions:
        - External source-origin labels are metadata only and do not imply implementation of those external standards.
        - A field can be applicable to more than one calculation method.

    Sign convention:
        - Not applicable; this function returns metadata counts.

    Unit convention:
        - Counts are dimensionless.
        - Units for fields are available through get_material_boundary_input_fields.

    Applicability:
        - Valid for implementation-status reports and runner prechecks for ISO 52016-1 input interfaces.

    Limitations:
        - The summary does not validate a complete project input model.
        - It does not apply Annex B defaults or national choices.

    Raises:
        None: This function does not raise under normal operation.

    Examples:
        >>> summarize_material_boundary_condition_input_tables()["tables_implemented"]
        ['13', '14', '15', '16', '17', '18', '19']

    Tests:
        Unit tests:
            - tests/test_materials_boundary_conditions.py::test_material_boundary_summary_counts
        Validation cases:
            - none_in_v0_28

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    tables = list_material_boundary_input_tables()
    method_counts: dict[str, int] = {"H": 0, "M": 0}
    external_origins = set()
    for fields in tables.values():
        for field in fields:
            for method in field.calculation_methods:
                if method in method_counts:
                    method_counts[method] += 1
            if field.source_origin not in {"Local"} and not field.source_origin.startswith("Local"):
                external_origins.add(field.source_origin)
    return {
        "tables_implemented": sorted(tables.keys(), key=int),
        "field_counts_by_table": {number: len(fields) for number, fields in tables.items()},
        "total_fields": sum(len(fields) for fields in tables.values()),
        "method_counts": method_counts,
        "external_or_default_origins": sorted(external_origins),
        "status": "implemented_as_data",
        "comment": "Input metadata only; values are not calculated and national/default choices are not applied silently.",
    }
