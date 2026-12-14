"""Annex D thermal-coupling helper equations for ISO 52016-1.

This module implements auditable helper calculations from Annex D for multi-zone
thermal coupling. It provides monthly inter-zone heat-transfer terms, ventilation
heat-transfer coefficient utilities, and iteration-control helpers. It does not
implement a complete coupled-zone hourly or monthly energy-need solver.
"""

from __future__ import annotations

from dataclasses import dataclass
from typing import Mapping


@dataclass(frozen=True)
class MonthlyInterzoneCouplingTerms:
    """
    Summary:
        Result data structure for Annex D monthly inter-zone coupling heat-transfer terms.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: Annex D.3 and Annex D.4
        Table/Equation: Equation D.1, Equation D.2, Equation D.3
        Audit ID: ISO52016_EQ_D_1_TR_INTERZONE_MONTHLY / ISO52016_EQ_D_1_VE_INTERZONE_MONTHLY / ISO52016_EQ_D_2_VENTILATION_COUPLING_Z_TO_Y / ISO52016_EQ_D_3_VENTILATION_COUPLING_Y_TO_Z

    Fields:
        source_zone_id:
            Type: str
            Unit: dimensionless identifier
            Meaning: Identifier of the calculated thermal zone z.
            Required: yes
            Default: none
            Valid range: non-empty string.
        adjacent_zone_id:
            Type: str
            Unit: dimensionless identifier
            Meaning: Identifier of adjacent thermal zone y.
            Required: yes
            Default: none
            Valid range: non-empty string different from source_zone_id.
        transmission_heat_transfer_kwh:
            Type: float
            Unit: kWh
            Meaning: Monthly inter-zone transmission heat-transfer term added to zone z.
            Required: yes
            Default: none
            Valid range: signed real value.
        ventilation_heat_transfer_z_to_y_kwh:
            Type: float
            Unit: kWh
            Meaning: Monthly inter-zone ventilation heat-transfer term for airflow from zone z to zone y.
            Required: yes
            Default: none
            Valid range: signed real value.
        ventilation_heat_transfer_y_to_z_kwh:
            Type: float
            Unit: kWh
            Meaning: Monthly inter-zone ventilation heat-transfer term for airflow from zone y to zone z when evaluated from zone y toward zone z.
            Required: yes
            Default: none
            Valid range: signed real value.
        ventilation_heat_transfer_z_to_y_w_k:
            Type: float
            Unit: W/K
            Meaning: Ventilation heat transfer coefficient from zone z to zone y.
            Required: yes
            Default: none
            Valid range: >= 0.
        ventilation_heat_transfer_y_to_z_w_k:
            Type: float
            Unit: W/K
            Meaning: Ventilation heat transfer coefficient from zone y to zone z.
            Required: yes
            Default: none
            Valid range: >= 0.

    Validation:
        - Heat-transfer coefficients are validated as non-negative before calculation.
        - Zone identifiers are required to be non-empty and different.
        - Duration is validated by the functions that create this result.

    Used by:
        - standard_core.annex_d_thermal_coupling.monthly_interzone_coupling_terms_kwh
    """

    source_zone_id: str
    adjacent_zone_id: str
    transmission_heat_transfer_kwh: float
    ventilation_heat_transfer_z_to_y_kwh: float
    ventilation_heat_transfer_y_to_z_kwh: float
    ventilation_heat_transfer_z_to_y_w_k: float
    ventilation_heat_transfer_y_to_z_w_k: float


def _non_negative_float(value: float, name: str) -> float:
    number = float(value)
    if number < 0.0:
        raise ValueError(f"{name} must be greater than or equal to zero")
    return number


def _positive_float(value: float, name: str) -> float:
    number = float(value)
    if number <= 0.0:
        raise ValueError(f"{name} must be positive")
    return number


def _zone_id(value: str, name: str) -> str:
    if not isinstance(value, str) or not value.strip():
        raise ValueError(f"{name} must be a non-empty string")
    return value.strip()


def ventilation_heat_transfer_coefficient_w_k(
    air_density_kg_m3: float,
    specific_heat_air_j_kgk: float,
    net_air_flow_m3_s: float,
) -> float:
    """
    Summary:
        Calculate an Annex D ventilation heat transfer coefficient between thermally coupled zones.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: Annex D.4
        Annex: D
        Equation/Table: Equation D.2 and Equation D.3
        Audit ID: ISO52016_EQ_D_2_VENTILATION_COUPLING_Z_TO_Y / ISO52016_EQ_D_3_VENTILATION_COUPLING_Y_TO_Z
        Normative status: normative

    Mathematical form:
        H_ve = rho_a * c_a * q_V

    Parameters:
        air_density_kg_m3:
            Type: float
            Unit: kg/m3
            Meaning: Air density used for the ventilation heat-transfer coefficient.
            Valid range: > 0.
            Source: Table 20 or explicitly altitude-adjusted input.
        specific_heat_air_j_kgk:
            Type: float
            Unit: J/(kg*K)
            Meaning: Specific heat of air at constant pressure.
            Valid range: > 0.
            Source: Table 20 or explicit input.
        net_air_flow_m3_s:
            Type: float
            Unit: m3/s
            Meaning: Net air flow rate in the selected inter-zone direction.
            Valid range: >= 0.
            Source: explicit Annex D.4 inter-zone input.

    Returns:
        Type: float
        Unit: W/K
        Meaning: Ventilation heat transfer coefficient in the selected inter-zone direction.

    Assumptions:
        - The air flow is a net directional flow supplied by the caller.
        - Air density and specific heat are not chosen silently by this function.

    Sign convention:
        - The returned coefficient is always non-negative.
        - Direction is represented by the caller through the selected net_air_flow_m3_s.

    Unit convention:
        - kg/m3 * J/(kg*K) * m3/s gives W/K.
        - No implicit conversion from m3/h is performed.

    Applicability:
        - Valid for Annex D.4 directional ventilation coupling coefficient preparation.

    Limitations:
        - This function does not calculate air-flow direction or air-flow rate.
        - This function does not solve the coupled-zone thermal balance.

    Raises:
        ValueError: If air density or specific heat is not positive, or if air flow is negative.

    Examples:
        >>> round(ventilation_heat_transfer_coefficient_w_k(1.204, 1006.0, 0.01), 5)
        12.11224

    Tests:
        Unit tests:
            - tests/test_annex_d_thermal_coupling.py::test_ventilation_heat_transfer_coefficient_normal_boundary_and_sign
        Validation cases:
            - none_in_v0_7

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    rho = _positive_float(air_density_kg_m3, "air_density_kg_m3")
    cp = _positive_float(specific_heat_air_j_kgk, "specific_heat_air_j_kgk")
    qv = _non_negative_float(net_air_flow_m3_s, "net_air_flow_m3_s")
    return rho * cp * qv


def monthly_interzone_transmission_heat_transfer_kwh(
    transmission_heat_transfer_w_k: float,
    source_zone_setpoint_temperature_c: float,
    adjacent_zone_actual_mean_temperature_c: float,
    duration_h: float,
) -> float:
    """
    Summary:
        Calculate the Annex D.3 monthly inter-zone transmission heat-transfer term for zone z.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: Annex D.3
        Annex: D
        Equation/Table: Equation D.1, transmission term
        Audit ID: ISO52016_EQ_D_1_TR_INTERZONE_MONTHLY
        Normative status: normative

    Mathematical form:
        Q_tr,zy,m = H_tr,zy * (theta_z,H/C,m - theta_y,mn,m) * Delta_t_m / 1000

    Parameters:
        transmission_heat_transfer_w_k:
            Type: float
            Unit: W/K
            Meaning: Transmission heat transfer coefficient between source zone z and adjacent zone y.
            Valid range: >= 0.
            Source: Annex D.4 explicit inter-zone input.
        source_zone_setpoint_temperature_c:
            Type: float
            Unit: °C
            Meaning: Heating or cooling set-point temperature used for the source zone z in the monthly balance.
            Valid range: numeric Celsius temperature.
            Source: Clause 6.6.11 set-point input or derived monthly calculation temperature.
        adjacent_zone_actual_mean_temperature_c:
            Type: float
            Unit: °C
            Meaning: Actual mean temperature of adjacent zone y, including overheating or undercooling where relevant.
            Valid range: numeric Celsius temperature.
            Source: Annex D.3 iterative coupled-zone procedure.
        duration_h:
            Type: float
            Unit: h
            Meaning: Duration of the monthly calculation interval.
            Valid range: > 0.
            Source: climatic/monthly input data.

    Returns:
        Type: float
        Unit: kWh
        Meaning: Signed monthly inter-zone transmission heat-transfer contribution to the source-zone heat transfer.

    Assumptions:
        - The source-zone calculation uses its set-point temperature, while the adjacent zone uses actual mean temperature.
        - Positive output means the source-zone set-point temperature is above the adjacent-zone actual mean temperature.

    Sign convention:
        - Positive value corresponds to heat transfer from source zone z toward adjacent zone y under the supplied temperature difference.
        - Negative value is possible when adjacent zone y is warmer than source zone z.

    Unit convention:
        - W multiplied by hours is converted to kWh by dividing by 1000.
        - Temperatures are Celsius differences; K difference is numerically equivalent.

    Applicability:
        - Valid for Annex D.3 monthly coupled-zone helper calculations.

    Limitations:
        - This function only calculates one coupling term; it does not update zone energy needs or utilization factors.

    Raises:
        ValueError: If the heat-transfer coefficient is negative or duration_h is not positive.

    Examples:
        >>> monthly_interzone_transmission_heat_transfer_kwh(30.0, 20.0, 18.0, 744.0)
        44.64

    Tests:
        Unit tests:
            - tests/test_annex_d_thermal_coupling.py::test_monthly_interzone_transmission_normal_boundary_and_sign
        Validation cases:
            - none_in_v0_7

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    h_tr = _non_negative_float(transmission_heat_transfer_w_k, "transmission_heat_transfer_w_k")
    duration = _positive_float(duration_h, "duration_h")
    delta_k = float(source_zone_setpoint_temperature_c) - float(adjacent_zone_actual_mean_temperature_c)
    return h_tr * delta_k * duration / 1000.0


def monthly_interzone_ventilation_heat_transfer_kwh(
    ventilation_heat_transfer_w_k: float,
    source_zone_setpoint_temperature_c: float,
    adjacent_zone_actual_mean_temperature_c: float,
    duration_h: float,
) -> float:
    """
    Summary:
        Calculate the Annex D.3 monthly inter-zone ventilation heat-transfer term for zone z.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: Annex D.3
        Annex: D
        Equation/Table: Equation D.1, ventilation term
        Audit ID: ISO52016_EQ_D_1_VE_INTERZONE_MONTHLY
        Normative status: normative

    Mathematical form:
        Q_ve,z->y,m = H_ve,z->y * (theta_z,H/C,m - theta_y,mn,m) * Delta_t_m / 1000

    Parameters:
        ventilation_heat_transfer_w_k:
            Type: float
            Unit: W/K
            Meaning: Directional ventilation heat transfer coefficient from source zone z to adjacent zone y.
            Valid range: >= 0.
            Source: Annex D.4, Equation D.2 or D.3.
        source_zone_setpoint_temperature_c:
            Type: float
            Unit: °C
            Meaning: Heating or cooling set-point temperature used for the source zone z in the monthly balance.
            Valid range: numeric Celsius temperature.
            Source: Clause 6.6.11 set-point input or derived monthly calculation temperature.
        adjacent_zone_actual_mean_temperature_c:
            Type: float
            Unit: °C
            Meaning: Actual mean temperature of adjacent zone y, including overheating or undercooling where relevant.
            Valid range: numeric Celsius temperature.
            Source: Annex D.3 iterative coupled-zone procedure.
        duration_h:
            Type: float
            Unit: h
            Meaning: Duration of the monthly calculation interval.
            Valid range: > 0.
            Source: climatic/monthly input data.

    Returns:
        Type: float
        Unit: kWh
        Meaning: Signed monthly inter-zone ventilation heat-transfer contribution in the selected direction.

    Assumptions:
        - The ventilation coefficient already represents the selected directional inter-zone air flow.
        - The adjacent-zone temperature is an actual mean temperature, not the adjacent-zone set-point.

    Sign convention:
        - Positive value corresponds to the source-zone set-point being warmer than the adjacent-zone actual mean temperature.
        - Negative value is possible when the adjacent zone is warmer than the source zone.

    Unit convention:
        - W multiplied by hours is converted to kWh by dividing by 1000.
        - Temperatures are Celsius differences; K difference is numerically equivalent.

    Applicability:
        - Valid for Annex D.3 monthly coupled-zone helper calculations.

    Limitations:
        - This function does not calculate directional air flow rates.
        - This function does not solve the coupled-zone thermal balance.

    Raises:
        ValueError: If the heat-transfer coefficient is negative or duration_h is not positive.

    Examples:
        >>> round(monthly_interzone_ventilation_heat_transfer_kwh(12.11224, 20.0, 18.0, 744.0), 5)
        18.02301

    Tests:
        Unit tests:
            - tests/test_annex_d_thermal_coupling.py::test_monthly_interzone_ventilation_normal_boundary_and_sign
        Validation cases:
            - none_in_v0_7

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    h_ve = _non_negative_float(ventilation_heat_transfer_w_k, "ventilation_heat_transfer_w_k")
    duration = _positive_float(duration_h, "duration_h")
    delta_k = float(source_zone_setpoint_temperature_c) - float(adjacent_zone_actual_mean_temperature_c)
    return h_ve * delta_k * duration / 1000.0


def monthly_interzone_coupling_terms_kwh(
    source_zone_id: str,
    adjacent_zone_id: str,
    transmission_heat_transfer_w_k: float,
    net_air_flow_z_to_y_m3_s: float,
    net_air_flow_y_to_z_m3_s: float,
    air_density_kg_m3: float,
    specific_heat_air_j_kgk: float,
    source_zone_setpoint_temperature_c: float,
    adjacent_zone_actual_mean_temperature_c: float,
    duration_h: float,
) -> MonthlyInterzoneCouplingTerms:
    """
    Summary:
        Calculate bundled Annex D.3/D.4 monthly inter-zone transmission and ventilation coupling terms.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: Annex D.3 and Annex D.4
        Annex: D
        Equation/Table: Equation D.1, Equation D.2, Equation D.3
        Audit ID: ISO52016_EQ_D_1_TR_INTERZONE_MONTHLY / ISO52016_EQ_D_1_VE_INTERZONE_MONTHLY / ISO52016_EQ_D_2_VENTILATION_COUPLING_Z_TO_Y / ISO52016_EQ_D_3_VENTILATION_COUPLING_Y_TO_Z
        Normative status: normative

    Mathematical form:
        H_ve = rho_a * c_a * q_V; Q = H * (theta_z,H/C,m - theta_y,mn,m) * Delta_t_m / 1000

    Parameters:
        source_zone_id:
            Type: str
            Unit: dimensionless identifier
            Meaning: Identifier of the calculated zone z.
            Valid range: non-empty string.
            Source: input/schema.
        adjacent_zone_id:
            Type: str
            Unit: dimensionless identifier
            Meaning: Identifier of adjacent zone y.
            Valid range: non-empty string different from source_zone_id.
            Source: input/schema.
        transmission_heat_transfer_w_k:
            Type: float
            Unit: W/K
            Meaning: Transmission heat transfer coefficient between zones z and y.
            Valid range: >= 0.
            Source: Annex D.4 explicit inter-zone input.
        net_air_flow_z_to_y_m3_s:
            Type: float
            Unit: m3/s
            Meaning: Net airflow rate from zone z to zone y.
            Valid range: >= 0.
            Source: Annex D.4 explicit inter-zone input.
        net_air_flow_y_to_z_m3_s:
            Type: float
            Unit: m3/s
            Meaning: Net airflow rate from zone y to zone z.
            Valid range: >= 0.
            Source: Annex D.4 explicit inter-zone input.
        air_density_kg_m3:
            Type: float
            Unit: kg/m3
            Meaning: Air density used in Equations D.2 and D.3.
            Valid range: > 0.
            Source: Table 20 or explicit altitude-adjusted input.
        specific_heat_air_j_kgk:
            Type: float
            Unit: J/(kg*K)
            Meaning: Specific heat of air at constant pressure.
            Valid range: > 0.
            Source: Table 20 or explicit input.
        source_zone_setpoint_temperature_c:
            Type: float
            Unit: °C
            Meaning: Monthly heating or cooling set-point/calculation temperature for source zone z.
            Valid range: numeric Celsius temperature.
            Source: Clause 6.6.11 input or result.
        adjacent_zone_actual_mean_temperature_c:
            Type: float
            Unit: °C
            Meaning: Actual monthly mean temperature of adjacent zone y.
            Valid range: numeric Celsius temperature.
            Source: Annex D.3 iterative calculation.
        duration_h:
            Type: float
            Unit: h
            Meaning: Monthly calculation interval duration.
            Valid range: > 0.
            Source: climatic/monthly input data.

    Returns:
        Type: MonthlyInterzoneCouplingTerms
        Unit: mixed; W/K coefficients and kWh heat-transfer terms.
        Meaning: Traceable bundle of Annex D coupling helper outputs.

    Assumptions:
        - Air flow in both directions is allowed only as explicit directional coefficients; zoning decisions remain outside this function.
        - The adjacent-zone temperature is the actual mean temperature from the iterative procedure.

    Sign convention:
        - Positive monthly heat-transfer terms correspond to source zone z being warmer than adjacent zone y.
        - Directional ventilation coefficients are non-negative and direction is encoded by the input names.

    Unit convention:
        - Air flow must be m3/s, not m3/h.
        - Monthly heat-transfer results are returned in kWh.

    Applicability:
        - Valid as a helper for Annex D monthly coupled-zone calculations before a complete coupled-zone solver is assembled.

    Limitations:
        - This function does not perform the Annex D.3 iteration over all zones.
        - It does not calculate the energy need or actual mean temperature of any zone.

    Raises:
        ValueError: If zone identifiers are empty or equal, or if physical coefficients violate their valid ranges.

    Examples:
        >>> result = monthly_interzone_coupling_terms_kwh('Z1', 'Z2', 30.0, 0.01, 0.005, 1.204, 1006.0, 20.0, 18.0, 744.0)
        >>> round(result.transmission_heat_transfer_kwh, 2)
        44.64

    Tests:
        Unit tests:
            - tests/test_annex_d_thermal_coupling.py::test_monthly_interzone_coupling_terms_bundle
        Validation cases:
            - none_in_v0_7

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    z_id = _zone_id(source_zone_id, "source_zone_id")
    y_id = _zone_id(adjacent_zone_id, "adjacent_zone_id")
    if z_id == y_id:
        raise ValueError("source_zone_id and adjacent_zone_id must be different")
    h_ve_z_y = ventilation_heat_transfer_coefficient_w_k(air_density_kg_m3, specific_heat_air_j_kgk, net_air_flow_z_to_y_m3_s)
    h_ve_y_z = ventilation_heat_transfer_coefficient_w_k(air_density_kg_m3, specific_heat_air_j_kgk, net_air_flow_y_to_z_m3_s)
    q_tr = monthly_interzone_transmission_heat_transfer_kwh(
        transmission_heat_transfer_w_k,
        source_zone_setpoint_temperature_c,
        adjacent_zone_actual_mean_temperature_c,
        duration_h,
    )
    q_ve_z_y = monthly_interzone_ventilation_heat_transfer_kwh(
        h_ve_z_y,
        source_zone_setpoint_temperature_c,
        adjacent_zone_actual_mean_temperature_c,
        duration_h,
    )
    q_ve_y_z = monthly_interzone_ventilation_heat_transfer_kwh(
        h_ve_y_z,
        adjacent_zone_actual_mean_temperature_c,
        source_zone_setpoint_temperature_c,
        duration_h,
    )
    return MonthlyInterzoneCouplingTerms(
        source_zone_id=z_id,
        adjacent_zone_id=y_id,
        transmission_heat_transfer_kwh=q_tr,
        ventilation_heat_transfer_z_to_y_kwh=q_ve_z_y,
        ventilation_heat_transfer_y_to_z_kwh=q_ve_y_z,
        ventilation_heat_transfer_z_to_y_w_k=h_ve_z_y,
        ventilation_heat_transfer_y_to_z_w_k=h_ve_y_z,
    )


def initial_actual_mean_temperatures_from_setpoints_c(zone_setpoint_temperatures_c: Mapping[str, float]) -> dict[str, float]:
    """
    Summary:
        Prepare Annex D.3 initial actual mean temperatures from zone set-point temperatures.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: Annex D.3
        Annex: D
        Equation/Table: Iterative procedure step 1
        Audit ID: ISO52016_PROC_D_3_INITIAL_ACTUAL_MEAN_TEMPERATURES
        Normative status: normative procedure

    Mathematical form:
        theta_y,mn,m initial = theta_y,set,m for each zone y

    Parameters:
        zone_setpoint_temperatures_c:
            Type: Mapping[str, float]
            Unit: °C by zone identifier
            Meaning: Heating or cooling set-point/calculation temperatures for the coupled thermal zones.
            Valid range: non-empty mapping with non-empty string keys and numeric Celsius values.
            Source: Clause 6.6.11 input or result.

    Returns:
        Type: dict[str, float]
        Unit: °C by zone identifier
        Meaning: Initial actual mean temperatures for the Annex D.3 iterative procedure.

    Assumptions:
        - The caller provides the correct mode-specific heating or cooling set-point temperatures.
        - No national default is applied.

    Sign convention:
        - Temperatures are ordinary Celsius values; no heat-flow sign convention applies.

    Unit convention:
        - Temperatures are in °C.
        - No conversion from kelvin is performed.

    Applicability:
        - Valid for starting Annex D.3 monthly coupled-zone iteration.

    Limitations:
        - This function only prepares initial temperatures; it does not calculate energy needs.

    Raises:
        ValueError: If the mapping is empty or contains invalid zone identifiers.

    Examples:
        >>> initial_actual_mean_temperatures_from_setpoints_c({'Z1': 20.0})
        {'Z1': 20.0}

    Tests:
        Unit tests:
            - tests/test_annex_d_thermal_coupling.py::test_initial_actual_mean_temperatures_from_setpoints
        Validation cases:
            - none_in_v0_7

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not isinstance(zone_setpoint_temperatures_c, Mapping) or not zone_setpoint_temperatures_c:
        raise ValueError("zone_setpoint_temperatures_c must be a non-empty mapping")
    result: dict[str, float] = {}
    for zone_id, value in zone_setpoint_temperatures_c.items():
        result[_zone_id(zone_id, "zone_id")] = float(value)
    return result


def actual_mean_temperature_iteration_status(
    previous_actual_mean_temperatures_c: Mapping[str, float],
    updated_actual_mean_temperatures_c: Mapping[str, float],
    acceptable_temperature_difference_c: float,
) -> dict[str, object]:
    """
    Summary:
        Check Annex D.3 coupled-zone iteration convergence against an explicit acceptable temperature difference.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: Annex D.3
        Annex: D
        Equation/Table: Iterative procedure step 4
        Audit ID: ISO52016_PROC_D_3_ITERATION_CONVERGENCE_CHECK
        Normative status: normative procedure with example criterion

    Mathematical form:
        converged = max(abs(theta_updated - theta_previous)) <= acceptable_temperature_difference_c

    Parameters:
        previous_actual_mean_temperatures_c:
            Type: Mapping[str, float]
            Unit: °C by zone identifier
            Meaning: Previous iteration actual mean temperatures.
            Valid range: non-empty mapping with non-empty string zone identifiers.
            Source: previous Annex D.3 iteration.
        updated_actual_mean_temperatures_c:
            Type: Mapping[str, float]
            Unit: °C by zone identifier
            Meaning: Updated actual mean temperatures after recalculating zone needs.
            Valid range: mapping with the same zone identifiers as previous_actual_mean_temperatures_c.
            Source: current Annex D.3 iteration.
        acceptable_temperature_difference_c:
            Type: float
            Unit: °C
            Meaning: Explicit convergence criterion for the maximum change in actual mean temperature.
            Valid range: > 0.
            Source: explicit input/configuration; the package does not silently apply the example value.

    Returns:
        Type: dict[str, object]
        Unit: mixed; °C for temperature differences and dimensionless Boolean for convergence.
        Meaning: Convergence status, maximum absolute difference, and per-zone differences.

    Assumptions:
        - Both mappings refer to the same coupled-zone set.
        - The caller explicitly selected the acceptable criterion.

    Sign convention:
        - Per-zone difference is updated minus previous temperature.
        - The convergence decision uses absolute temperature differences.

    Unit convention:
        - Temperatures and criterion are in °C; temperature differences are equivalent to K.

    Applicability:
        - Valid for controlling an Annex D.3 monthly coupled-zone iterative procedure.

    Limitations:
        - This function does not perform the energy-need calculation inside an iteration.

    Raises:
        ValueError: If mappings are empty, contain different zone identifiers, or criterion is not positive.

    Examples:
        >>> actual_mean_temperature_iteration_status({'Z1': 20.0}, {'Z1': 20.2}, 0.3)['converged']
        True

    Tests:
        Unit tests:
            - tests/test_annex_d_thermal_coupling.py::test_actual_mean_temperature_iteration_status_converged_and_not_converged
        Validation cases:
            - none_in_v0_7

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    criterion = _positive_float(acceptable_temperature_difference_c, "acceptable_temperature_difference_c")
    if not isinstance(previous_actual_mean_temperatures_c, Mapping) or not previous_actual_mean_temperatures_c:
        raise ValueError("previous_actual_mean_temperatures_c must be a non-empty mapping")
    if not isinstance(updated_actual_mean_temperatures_c, Mapping) or not updated_actual_mean_temperatures_c:
        raise ValueError("updated_actual_mean_temperatures_c must be a non-empty mapping")
    previous = {_zone_id(k, "zone_id"): float(v) for k, v in previous_actual_mean_temperatures_c.items()}
    updated = {_zone_id(k, "zone_id"): float(v) for k, v in updated_actual_mean_temperatures_c.items()}
    if set(previous) != set(updated):
        raise ValueError("previous and updated actual mean temperature mappings must have the same zone identifiers")
    differences = {zone_id: updated[zone_id] - previous[zone_id] for zone_id in sorted(previous)}
    max_abs = max(abs(value) for value in differences.values())
    return {
        "converged": max_abs <= criterion,
        "maximum_absolute_difference_c": max_abs,
        "acceptable_temperature_difference_c": criterion,
        "differences_c": differences,
        "zones_requiring_iteration": [zone_id for zone_id, value in differences.items() if abs(value) > criterion],
    }
