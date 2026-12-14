"""Hourly zone-level energy-balance helpers for ISO 52016-1 Clause 6.5.6.

This module starts Clause 6.5.6 by implementing the square-matrix system
interface from Equation (37) and the thermal-zone air-node energy-balance
assembly from Equation (38). It deliberately does not implement the building-
element node balance equations from Clause 6.5.6.3; those are reserved for a
separate, auditable implementation step.
"""

from __future__ import annotations

import json
from collections.abc import Mapping, Sequence
from pathlib import Path
from typing import Any


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause656_hourly_zone_energy_balance.json"


def _as_float(value: float, name: str) -> float:
    try:
        return float(value)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{name} must be numeric") from exc


def _as_positive_float(value: float, name: str) -> float:
    number = _as_float(value, name)
    if number <= 0.0:
        raise ValueError(f"{name} must be greater than zero")
    return number


def _as_non_negative_float(value: float, name: str) -> float:
    number = _as_float(value, name)
    if number < 0.0:
        raise ValueError(f"{name} must be greater than or equal to zero")
    return number


def _as_fraction(value: float, name: str) -> float:
    number = _as_float(value, name)
    if number < 0.0 or number > 1.0:
        raise ValueError(f"{name} must be between 0 and 1")
    return number


def _as_float_list(values: Sequence[float], name: str) -> list[float]:
    if not isinstance(values, Sequence) or isinstance(values, (str, bytes)):
        raise ValueError(f"{name} must be a sequence of numeric values")
    return [_as_float(value, f"{name}[{i}]") for i, value in enumerate(values)]


def _as_non_negative_float_list(values: Sequence[float], name: str) -> list[float]:
    parsed = _as_float_list(values, name)
    for i, value in enumerate(parsed):
        if value < 0.0:
            raise ValueError(f"{name}[{i}] must be greater than or equal to zero")
    return parsed


def _validate_equal_length(left: Sequence[Any], left_name: str, right: Sequence[Any], right_name: str) -> None:
    if len(left) != len(right):
        raise ValueError(f"{left_name} and {right_name} must have equal length")


def load_hourly_zone_energy_balance_metadata() -> dict[str, Any]:
    """
    Summary:
        Load traceability metadata for the Clause 6.5.6 hourly zone energy-balance helper implementation.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6
        Annex: None
        Equation/Table: Equations (37) and (38); Tables A.11 and B.11
        Audit ID: ISO52016_CLAUSE_656_METADATA
        Normative status: normative equations with Annex A/B choice metadata

    Mathematical form:
        Read-only metadata lookup; no thermal calculation is performed.

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function takes no parameters.
            Valid range: not applicable
            Source: package data file

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless metadata
        Meaning: Metadata describing implemented Equation (37), Equation (38), and convective-fraction table data.

    Assumptions:
        - The package data file is distributed with the generated package.
        - Metadata are short traceability descriptions and do not reproduce copyrighted standard text.

    Sign convention:
        - Not applicable; this function only loads metadata.

    Unit convention:
        - Units are stored as strings in the metadata file.

    Applicability:
        - Applies to audit/reporting uses of the v0.26 Clause 6.5.6 helper layer.

    Limitations:
        - Does not validate that the metadata file is complete against the full standard.

    Raises:
        FileNotFoundError: If the metadata file is missing.
        json.JSONDecodeError: If the metadata file is not valid JSON.

    Examples:
        >>> load_hourly_zone_energy_balance_metadata()["clause"]
        '6.5.6'

    Tests:
        Unit tests:
            - tests/test_hourly_zone_energy_balance.py::test_metadata_loads
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return json.loads(_data_path().read_text(encoding="utf-8"))


def validate_matrix_system_37(matrix_a: Sequence[Sequence[float]], vector_b: Sequence[float]) -> dict[str, Any]:
    """
    Summary:
        Validate the square linear system structure used by the Clause 6.5.6 hourly node-temperature equation.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6.1
        Annex: None
        Equation/Table: Equation (37)
        Audit ID: ISO52016_EQ_37
        Normative status: normative

    Mathematical form:
        Check that A is an n by n matrix and B is a vector of length n for A X = B.

    Parameters:
        matrix_a:
            Type: Sequence[Sequence[float]]
            Unit: mixed coefficient units
            Meaning: Matrix A containing known coefficients from Clause 6.5.6.2 and 6.5.6.3 node-balance equations.
            Valid range: non-empty square numeric matrix
            Source: upstream hourly balance assembly
        vector_b:
            Type: Sequence[float]
            Unit: mixed right-hand-side units
            Meaning: State vector B containing known right-hand-side terms.
            Valid range: non-empty numeric vector with length equal to matrix dimension
            Source: upstream hourly balance assembly

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless structural status
        Meaning: Validation status, matrix dimension, and equation reference.

    Assumptions:
        - Matrix coefficients have already been assembled using consistent row units.
        - This function only checks structure, not physical meaning.

    Sign convention:
        - Matrix signs are preserved as provided by the caller.

    Unit convention:
        - Coefficients may mix W/K and other node-balance coefficient units according to the assembled row.

    Applicability:
        - Applies before solving or auditing an Equation (37) linear system.

    Limitations:
        - Does not assemble element-level equations.
        - Does not check conditioning or numerical stability beyond structural validity.

    Raises:
        ValueError: If the matrix is empty, non-square, non-numeric, or not compatible with vector_b.

    Examples:
        >>> validate_matrix_system_37([[2.0, 0.0], [0.0, 3.0]], [4.0, 9.0])["dimension"]
        2

    Tests:
        Unit tests:
            - tests/test_hourly_zone_energy_balance.py::test_validate_matrix_system_equation_37
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not isinstance(matrix_a, Sequence) or isinstance(matrix_a, (str, bytes)) or len(matrix_a) == 0:
        raise ValueError("matrix_a must be a non-empty sequence of rows")
    dimension = len(matrix_a)
    parsed_rows: list[list[float]] = []
    for row_index, row in enumerate(matrix_a):
        if not isinstance(row, Sequence) or isinstance(row, (str, bytes)):
            raise ValueError(f"matrix_a[{row_index}] must be a numeric row sequence")
        if len(row) != dimension:
            raise ValueError("matrix_a must be square")
        parsed_rows.append([_as_float(value, f"matrix_a[{row_index}][{col_index}]") for col_index, value in enumerate(row)])
    parsed_vector = _as_float_list(vector_b, "vector_b")
    if len(parsed_vector) != dimension:
        raise ValueError("vector_b length must equal matrix dimension")
    return {
        "equation": "37",
        "valid": True,
        "dimension": dimension,
        "matrix_a": parsed_rows,
        "vector_b": parsed_vector,
    }


def solve_matrix_system_37(matrix_a: Sequence[Sequence[float]], vector_b: Sequence[float]) -> list[float]:
    """
    Summary:
        Solve the Clause 6.5.6 square node-temperature system using a deterministic Gaussian-elimination routine.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6.1
        Annex: None
        Equation/Table: Equation (37)
        Audit ID: ISO52016_EQ_37
        Normative status: normative

    Mathematical form:
        Solve A X = B for the node-temperature vector X.

    Parameters:
        matrix_a:
            Type: Sequence[Sequence[float]]
            Unit: mixed coefficient units
            Meaning: Square matrix A containing assembled hourly balance coefficients.
            Valid range: non-empty non-singular square numeric matrix
            Source: upstream hourly balance assembly
        vector_b:
            Type: Sequence[float]
            Unit: mixed right-hand-side units
            Meaning: State vector B containing assembled known terms.
            Valid range: numeric vector with length equal to matrix dimension
            Source: upstream hourly balance assembly

    Returns:
        Type: list[float]
        Unit: °C for a complete ISO 52016-1 temperature system
        Meaning: Solved node-temperature vector X, preserving the caller's node ordering.

    Assumptions:
        - The matrix system is already fully assembled from Clause 6.5.6.2 and future Clause 6.5.6.3 helpers.
        - The matrix is non-singular.

    Sign convention:
        - Coefficient signs follow the assembled matrix; this function does not alter the physical sign convention.

    Unit convention:
        - The solved vector has the units implied by the assembled system; for the full hourly method these are Celsius temperatures.

    Applicability:
        - Applies to Equation (37) after all required node-balance equations are assembled.

    Limitations:
        - Does not assemble the matrix.
        - Does not implement sparse or iterative solvers.
        - Does not by itself constitute the complete Clause 6.5 hourly method.

    Raises:
        ValueError: If the system is structurally invalid or numerically singular.

    Examples:
        >>> solve_matrix_system_37([[2.0, 0.0], [0.0, 3.0]], [4.0, 9.0])
        [2.0, 3.0]

    Tests:
        Unit tests:
            - tests/test_hourly_zone_energy_balance.py::test_solve_matrix_system_equation_37
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    validated = validate_matrix_system_37(matrix_a, vector_b)
    a = [row[:] for row in validated["matrix_a"]]
    b = validated["vector_b"][:]
    n = validated["dimension"]

    for pivot_index in range(n):
        max_row = max(range(pivot_index, n), key=lambda r: abs(a[r][pivot_index]))
        pivot_value = a[max_row][pivot_index]
        if abs(pivot_value) < 1e-12:
            raise ValueError("matrix_a is singular or ill-conditioned at the selected tolerance")
        if max_row != pivot_index:
            a[pivot_index], a[max_row] = a[max_row], a[pivot_index]
            b[pivot_index], b[max_row] = b[max_row], b[pivot_index]
        pivot_value = a[pivot_index][pivot_index]
        for row_index in range(pivot_index + 1, n):
            factor = a[row_index][pivot_index] / pivot_value
            if factor == 0.0:
                continue
            for col_index in range(pivot_index, n):
                a[row_index][col_index] -= factor * a[pivot_index][col_index]
            b[row_index] -= factor * b[pivot_index]

    x = [0.0 for _ in range(n)]
    for row_index in range(n - 1, -1, -1):
        diagonal = a[row_index][row_index]
        if abs(diagonal) < 1e-12:
            raise ValueError("matrix_a is singular or ill-conditioned at the selected tolerance")
        known_sum = sum(a[row_index][col_index] * x[col_index] for col_index in range(row_index + 1, n))
        x[row_index] = (b[row_index] - known_sum) / diagonal
    return x


def assemble_zone_air_balance_equation_38(
    internal_thermal_capacity_j_k: float,
    time_step_s: float,
    element_areas_m2: Sequence[float],
    internal_convective_heat_transfer_coefficients_w_m2k: Sequence[float],
    ventilation_heat_transfer_coefficients_w_k: Sequence[float],
    supply_temperatures_c: Sequence[float],
    thermal_bridge_heat_transfer_coefficient_w_k: float,
    previous_internal_air_temperature_c: float,
    external_air_temperature_c: float,
    internal_heat_gain_w: float,
    solar_heat_gain_w: float,
    heating_cooling_load_w: float,
    convective_fraction_internal_gains: float,
    convective_fraction_solar_gains: float,
    convective_fraction_heating_cooling_system: float,
) -> dict[str, Any]:
    """
    Summary:
        Assemble the zone air-node row of the hourly energy-balance matrix for a thermal zone.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6.2
        Annex: None
        Equation/Table: Equation (38)
        Audit ID: ISO52016_EQ_38
        Normative status: normative

    Mathematical form:
        (C_int/dt + sum(A_el h_ci) + sum(H_ve) + H_tr,tb) theta_air - sum(A_el h_ci theta_surface,el) = C_int/dt theta_air,prev + sum(H_ve theta_sup) + H_tr,tb theta_e + f_int,c Phi_int + f_sol,c Phi_sol + f_HC,c Phi_HC.

    Parameters:
        internal_thermal_capacity_j_k:
            Type: float
            Unit: J/K
            Meaning: Internal thermal capacity of the thermal zone.
            Valid range: >= 0 J/K
            Source: Clause 6.5.11 or explicit input
        time_step_s:
            Type: float
            Unit: s
            Meaning: Length of the hourly calculation interval.
            Valid range: > 0 s
            Source: Clause 6.5.2 / explicit input
        element_areas_m2:
            Type: Sequence[float]
            Unit: m²
            Meaning: Areas of building elements connected to the thermal-zone air node by internal convection.
            Valid range: each value >= 0 m²
            Source: Clause 6.5.8 / explicit input
        internal_convective_heat_transfer_coefficients_w_m2k:
            Type: Sequence[float]
            Unit: W/(m²·K)
            Meaning: Internal convective surface heat-transfer coefficients for the same elements.
            Valid range: each value >= 0 W/(m²·K)
            Source: Clause 6.5.7 / explicit input
        ventilation_heat_transfer_coefficients_w_k:
            Type: Sequence[float]
            Unit: W/K
            Meaning: Heat-transfer coefficients for ventilation flow elements entering the zone.
            Valid range: each value >= 0 W/K
            Source: Clause 6.5.10 / explicit input
        supply_temperatures_c:
            Type: Sequence[float]
            Unit: °C
            Meaning: Supply temperatures for the same ventilation flow elements.
            Valid range: numeric values
            Source: Clause 6.5.10 / explicit input
        thermal_bridge_heat_transfer_coefficient_w_k:
            Type: float
            Unit: W/K
            Meaning: Overall heat-transfer coefficient for thermal bridges connected to external air temperature.
            Valid range: >= 0 W/K
            Source: Clause 6.5.8.5 / explicit input
        previous_internal_air_temperature_c:
            Type: float
            Unit: °C
            Meaning: Internal air temperature in the previous time interval.
            Valid range: numeric
            Source: previous hourly state
        external_air_temperature_c:
            Type: float
            Unit: °C
            Meaning: External air temperature for the current time interval.
            Valid range: numeric
            Source: EPB M1-13 or explicit input
        internal_heat_gain_w:
            Type: float
            Unit: W
            Meaning: Total internal heat gain in the zone.
            Valid range: numeric; negative values may represent cold sources
            Source: Clause 6.5.12 / explicit input
        solar_heat_gain_w:
            Type: float
            Unit: W
            Meaning: Directly transmitted solar heat gain into the zone.
            Valid range: numeric; normally >= 0 W
            Source: Clause 6.5.13 / explicit input
        heating_cooling_load_w:
            Type: float
            Unit: W
            Meaning: Combined sensible heating/cooling load used in the zone balance.
            Valid range: numeric; positive heating, negative cooling
            Source: Clause 6.5.4 / 6.5.5 / explicit input
        convective_fraction_internal_gains:
            Type: float
            Unit: dimensionless
            Meaning: Convective fraction of internal gains.
            Valid range: 0 to 1
            Source: Table A.11/B.11 or explicit input
        convective_fraction_solar_gains:
            Type: float
            Unit: dimensionless
            Meaning: Convective fraction of solar gains.
            Valid range: 0 to 1
            Source: Table A.11/B.11 or explicit input
        convective_fraction_heating_cooling_system:
            Type: float
            Unit: dimensionless
            Meaning: Convective fraction of heating/cooling system heat supply or extraction.
            Valid range: 0 to 1
            Source: Table A.11/B.11, EPB M3-1/M4-1, or explicit input

    Returns:
        Type: dict[str, Any]
        Unit: W/K coefficients and W right-hand side
        Meaning: Matrix-row coefficients for the internal air node and Equation (38) right-hand-side terms.

    Assumptions:
        - Building-element internal surface temperatures remain unknowns in the larger matrix system.
        - The caller supplies all convective fractions explicitly.
        - Thermal bridges are coupled to external air temperature as represented in Equation (38).

    Sign convention:
        - Heating/cooling load is positive for heating and negative for cooling.
        - Internal-surface coupling coefficients are negative on the left-hand side.
        - Positive right-hand-side heat gains warm the air node.

    Unit convention:
        - C_int/dt is converted from J/K over seconds to W/K.
        - W/K multiplied by °C gives W in the assembled row.

    Applicability:
        - Applies to the thermal-zone air-node balance row of the hourly method.

    Limitations:
        - Does not assemble building-element node balance rows from Clause 6.5.6.3.
        - Does not solve the full matrix unless used with Equation (37) helpers.
        - Does not apply Table B.11 defaults silently.

    Raises:
        ValueError: If sequence lengths, units, sign constraints, or fractions are invalid.

    Examples:
        >>> row = assemble_zone_air_balance_equation_38(360000.0, 3600.0, [10.0], [2.0], [30.0], [18.0], 5.0, 20.0, 0.0, 100.0, 50.0, 200.0, 0.4, 0.1, 0.4)
        >>> row["air_temperature_coefficient_w_k"]
        155.0

    Tests:
        Unit tests:
            - tests/test_hourly_zone_energy_balance.py::test_assemble_zone_air_balance_equation_38
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    capacity = _as_non_negative_float(internal_thermal_capacity_j_k, "internal_thermal_capacity_j_k")
    step = _as_positive_float(time_step_s, "time_step_s")
    areas = _as_non_negative_float_list(element_areas_m2, "element_areas_m2")
    hci_values = _as_non_negative_float_list(
        internal_convective_heat_transfer_coefficients_w_m2k,
        "internal_convective_heat_transfer_coefficients_w_m2k",
    )
    _validate_equal_length(areas, "element_areas_m2", hci_values, "internal_convective_heat_transfer_coefficients_w_m2k")
    ventilation_coeffs = _as_non_negative_float_list(ventilation_heat_transfer_coefficients_w_k, "ventilation_heat_transfer_coefficients_w_k")
    supply_temperatures = _as_float_list(supply_temperatures_c, "supply_temperatures_c")
    _validate_equal_length(ventilation_coeffs, "ventilation_heat_transfer_coefficients_w_k", supply_temperatures, "supply_temperatures_c")
    bridge = _as_non_negative_float(thermal_bridge_heat_transfer_coefficient_w_k, "thermal_bridge_heat_transfer_coefficient_w_k")
    previous_air = _as_float(previous_internal_air_temperature_c, "previous_internal_air_temperature_c")
    external_air = _as_float(external_air_temperature_c, "external_air_temperature_c")
    internal_gain = _as_float(internal_heat_gain_w, "internal_heat_gain_w")
    solar_gain = _as_float(solar_heat_gain_w, "solar_heat_gain_w")
    hc_load = _as_float(heating_cooling_load_w, "heating_cooling_load_w")
    f_int = _as_fraction(convective_fraction_internal_gains, "convective_fraction_internal_gains")
    f_sol = _as_fraction(convective_fraction_solar_gains, "convective_fraction_solar_gains")
    f_hc = _as_fraction(convective_fraction_heating_cooling_system, "convective_fraction_heating_cooling_system")

    capacity_coefficient_w_k = capacity / step
    element_couplings_w_k = [area * hci for area, hci in zip(areas, hci_values)]
    ventilation_coefficient_sum_w_k = sum(ventilation_coeffs)
    air_temperature_coefficient_w_k = capacity_coefficient_w_k + sum(element_couplings_w_k) + ventilation_coefficient_sum_w_k + bridge
    surface_temperature_coefficients_w_k = [-coupling for coupling in element_couplings_w_k]
    rhs_capacity_w = capacity_coefficient_w_k * previous_air
    rhs_ventilation_w = sum(coefficient * temperature for coefficient, temperature in zip(ventilation_coeffs, supply_temperatures))
    rhs_thermal_bridge_w = bridge * external_air
    rhs_internal_gains_w = f_int * internal_gain
    rhs_solar_gains_w = f_sol * solar_gain
    rhs_heating_cooling_load_w = f_hc * hc_load
    rhs_total_w = rhs_capacity_w + rhs_ventilation_w + rhs_thermal_bridge_w + rhs_internal_gains_w + rhs_solar_gains_w + rhs_heating_cooling_load_w

    return {
        "equation": "38",
        "capacity_coefficient_w_k": capacity_coefficient_w_k,
        "element_convective_couplings_w_k": element_couplings_w_k,
        "air_temperature_coefficient_w_k": air_temperature_coefficient_w_k,
        "surface_temperature_coefficients_w_k": surface_temperature_coefficients_w_k,
        "ventilation_heat_transfer_sum_w_k": ventilation_coefficient_sum_w_k,
        "thermal_bridge_heat_transfer_coefficient_w_k": bridge,
        "rhs_terms_w": {
            "capacity_previous_air_w": rhs_capacity_w,
            "ventilation_supply_w": rhs_ventilation_w,
            "thermal_bridge_external_air_w": rhs_thermal_bridge_w,
            "convective_internal_gains_w": rhs_internal_gains_w,
            "convective_solar_gains_w": rhs_solar_gains_w,
            "convective_heating_cooling_load_w": rhs_heating_cooling_load_w,
        },
        "rhs_total_w": rhs_total_w,
        "matrix_row_comment": "air_coefficient * theta_air + sum(surface_coefficients[i] * theta_surface_i) = rhs_total_w",
    }


def evaluate_zone_air_balance_residual_w(
    balance_row: Mapping[str, Any],
    internal_air_temperature_c: float,
    internal_surface_temperatures_c: Sequence[float],
) -> float:
    """
    Summary:
        Evaluate the residual of an assembled Clause 6.5.6.2 zone air-node energy-balance row.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6.2
        Annex: None
        Equation/Table: Equation (38)
        Audit ID: ISO52016_EQ_38
        Normative status: normative

    Mathematical form:
        residual = a_air theta_air + sum(a_surface,i theta_surface,i) - B.

    Parameters:
        balance_row:
            Type: Mapping[str, Any]
            Unit: W/K and W
            Meaning: Row data returned by assemble_zone_air_balance_equation_38.
            Valid range: contains air coefficient, surface coefficients, and right-hand-side total
            Source: Equation (38) assembly helper
        internal_air_temperature_c:
            Type: float
            Unit: °C
            Meaning: Trial or solved internal air temperature.
            Valid range: numeric
            Source: Equation (37) solution or explicit test input
        internal_surface_temperatures_c:
            Type: Sequence[float]
            Unit: °C
            Meaning: Trial or solved internal surface temperatures corresponding to the surface coefficients.
            Valid range: numeric sequence with matching length
            Source: Equation (37) solution or explicit test input

    Returns:
        Type: float
        Unit: W
        Meaning: Left-hand side minus right-hand side; zero means the row is exactly balanced.

    Assumptions:
        - The balance row was assembled with consistent element ordering.
        - Celsius temperature differences are valid in the linear balance expression.

    Sign convention:
        - A positive residual means the left-hand side exceeds the known right-hand side.

    Unit convention:
        - W/K multiplied by °C gives W.

    Applicability:
        - Applies to residual checks for the Clause 6.5.6.2 air-node row.

    Limitations:
        - Does not validate or solve building-element node rows.
        - Does not determine whether the overall hourly matrix is physically complete.

    Raises:
        ValueError: If required row fields are missing or vector lengths are incompatible.

    Examples:
        >>> row = {"air_temperature_coefficient_w_k": 2.0, "surface_temperature_coefficients_w_k": [-1.0], "rhs_total_w": 20.0}
        >>> evaluate_zone_air_balance_residual_w(row, 15.0, [10.0])
        0.0

    Tests:
        Unit tests:
            - tests/test_hourly_zone_energy_balance.py::test_evaluate_zone_air_balance_residual_equation_38
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not isinstance(balance_row, Mapping):
        raise ValueError("balance_row must be a mapping")
    try:
        air_coefficient = _as_float(balance_row["air_temperature_coefficient_w_k"], "balance_row.air_temperature_coefficient_w_k")
        surface_coefficients = _as_float_list(balance_row["surface_temperature_coefficients_w_k"], "balance_row.surface_temperature_coefficients_w_k")
        rhs_total = _as_float(balance_row["rhs_total_w"], "balance_row.rhs_total_w")
    except KeyError as exc:
        raise ValueError(f"balance_row missing required field {exc.args[0]}") from exc
    surface_temperatures = _as_float_list(internal_surface_temperatures_c, "internal_surface_temperatures_c")
    _validate_equal_length(surface_coefficients, "surface coefficients", surface_temperatures, "internal_surface_temperatures_c")
    air_temperature = _as_float(internal_air_temperature_c, "internal_air_temperature_c")
    lhs_w = air_coefficient * air_temperature + sum(coefficient * temperature for coefficient, temperature in zip(surface_coefficients, surface_temperatures))
    return lhs_w - rhs_total


def summarize_hourly_zone_energy_balance_6_5_6_start(input_data: Mapping[str, Any]) -> dict[str, Any]:
    """
    Summary:
        Run the v0.26 Clause 6.5.6 hourly zone energy-balance precheck from explicit input data.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6
        Annex: None
        Equation/Table: Equations (37) and (38); Tables A.11 and B.11
        Audit ID: ISO52016_PROC_HOURLY_ZONE_BALANCE_656_START
        Normative status: normative equations implemented as helper/precheck procedures

    Mathematical form:
        Assemble Equation (38), optionally evaluate its residual, and optionally solve an explicit Equation (37) matrix.

    Parameters:
        input_data:
            Type: Mapping[str, Any]
            Unit: mixed JSON-compatible input data
            Meaning: Explicit inputs for Equation (38), optional residual evaluation, and optional Equation (37) solve.
            Valid range: mapping with required Equation (38) fields and optional matrix system fields
            Source: user-facing JSON case or tests

    Returns:
        Type: dict[str, Any]
        Unit: mixed W/K, W, °C, and status metadata
        Meaning: Summary of assembled zone air-balance row, optional residual, optional matrix solution, and metadata status.

    Assumptions:
        - No Table B.11 default fractions are applied unless the caller explicitly passes those values.
        - Any matrix system supplied by the caller is already complete and includes all required node-balance rows.

    Sign convention:
        - Heating/cooling load is positive for heating and negative for cooling.
        - Matrix row residual is left-hand side minus right-hand side.

    Unit convention:
        - Time-step input is seconds.
        - Thermal capacity is J/K.
        - Heat-transfer coefficients are W/K or W/(m²·K).
        - Temperatures are °C.

    Applicability:
        - Applies to v0.26 hourly balance prechecks before implementing the full Clause 6.5.6.3 building-element balance.

    Limitations:
        - Does not assemble the full ISO 52016-1 hourly matrix.
        - Does not implement building-element node balance equations.
        - Does not reproduce Clause 7.2 verification cases.

    Raises:
        ValueError: If required inputs are missing or invalid.

    Examples:
        >>> result = summarize_hourly_zone_energy_balance_6_5_6_start({"zone_id": "Z1", "internal_thermal_capacity_j_k": 360000.0, "time_step_s": 3600.0, "element_areas_m2": [10.0], "internal_convective_heat_transfer_coefficients_w_m2k": [2.0], "ventilation_heat_transfer_coefficients_w_k": [30.0], "supply_temperatures_c": [18.0], "thermal_bridge_heat_transfer_coefficient_w_k": 5.0, "previous_internal_air_temperature_c": 20.0, "external_air_temperature_c": 0.0, "internal_heat_gain_w": 100.0, "solar_heat_gain_w": 50.0, "heating_cooling_load_w": 200.0, "convective_fraction_internal_gains": 0.4, "convective_fraction_solar_gains": 0.1, "convective_fraction_heating_cooling_system": 0.4})
        >>> result["status"]
        'clause_6_5_6_zone_air_balance_row_assembled_full_hourly_solver_not_implemented'

    Tests:
        Unit tests:
            - tests/test_hourly_zone_energy_balance.py::test_summarize_hourly_zone_energy_balance_precheck
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not isinstance(input_data, Mapping):
        raise ValueError("input_data must be a mapping")
    required = [
        "internal_thermal_capacity_j_k",
        "time_step_s",
        "element_areas_m2",
        "internal_convective_heat_transfer_coefficients_w_m2k",
        "ventilation_heat_transfer_coefficients_w_k",
        "supply_temperatures_c",
        "thermal_bridge_heat_transfer_coefficient_w_k",
        "previous_internal_air_temperature_c",
        "external_air_temperature_c",
        "internal_heat_gain_w",
        "solar_heat_gain_w",
        "heating_cooling_load_w",
        "convective_fraction_internal_gains",
        "convective_fraction_solar_gains",
        "convective_fraction_heating_cooling_system",
    ]
    missing = [key for key in required if key not in input_data]
    if missing:
        raise ValueError(f"input_data missing required fields: {missing}")
    row = assemble_zone_air_balance_equation_38(
        internal_thermal_capacity_j_k=input_data["internal_thermal_capacity_j_k"],
        time_step_s=input_data["time_step_s"],
        element_areas_m2=input_data["element_areas_m2"],
        internal_convective_heat_transfer_coefficients_w_m2k=input_data["internal_convective_heat_transfer_coefficients_w_m2k"],
        ventilation_heat_transfer_coefficients_w_k=input_data["ventilation_heat_transfer_coefficients_w_k"],
        supply_temperatures_c=input_data["supply_temperatures_c"],
        thermal_bridge_heat_transfer_coefficient_w_k=input_data["thermal_bridge_heat_transfer_coefficient_w_k"],
        previous_internal_air_temperature_c=input_data["previous_internal_air_temperature_c"],
        external_air_temperature_c=input_data["external_air_temperature_c"],
        internal_heat_gain_w=input_data["internal_heat_gain_w"],
        solar_heat_gain_w=input_data["solar_heat_gain_w"],
        heating_cooling_load_w=input_data["heating_cooling_load_w"],
        convective_fraction_internal_gains=input_data["convective_fraction_internal_gains"],
        convective_fraction_solar_gains=input_data["convective_fraction_solar_gains"],
        convective_fraction_heating_cooling_system=input_data["convective_fraction_heating_cooling_system"],
    )
    residual = None
    if "internal_air_temperature_c" in input_data or "internal_surface_temperatures_c" in input_data:
        if "internal_air_temperature_c" not in input_data or "internal_surface_temperatures_c" not in input_data:
            raise ValueError("both internal_air_temperature_c and internal_surface_temperatures_c are required for residual evaluation")
        residual = evaluate_zone_air_balance_residual_w(
            row,
            internal_air_temperature_c=input_data["internal_air_temperature_c"],
            internal_surface_temperatures_c=input_data["internal_surface_temperatures_c"],
        )
    matrix_solution = None
    if "matrix_a" in input_data or "vector_b" in input_data:
        if "matrix_a" not in input_data or "vector_b" not in input_data:
            raise ValueError("both matrix_a and vector_b are required for Equation (37) solution")
        matrix_solution = solve_matrix_system_37(input_data["matrix_a"], input_data["vector_b"])
    return {
        "zone_id": input_data.get("zone_id"),
        "equations": ["37", "38"],
        "zone_air_balance_row": row,
        "residual_w": residual,
        "matrix_solution_vector": matrix_solution,
        "convective_fraction_source": input_data.get("convective_fraction_source", "explicit_input_no_default_applied_silently"),
        "status": "clause_6_5_6_zone_air_balance_row_assembled_full_hourly_solver_not_implemented",
    }
