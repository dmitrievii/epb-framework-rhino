"""Hourly/subhourly time-series driver for ISO 52017-1 surface-air load-control steps."""

from __future__ import annotations

from dataclasses import dataclass
from math import isfinite
from typing import Any

from .coefficient_builder import AirBalanceInput, InternalSurfaceBalanceInput
from .load_control import (
    SensibleLoadControlInput,
    SurfaceAirLoadControlBuildResult,
    build_surface_air_system_with_load_control_c,
    surface_air_load_control_build_result_to_dict,
)


@dataclass(frozen=True)
class AirNodeCapacityInput:
    """
    Summary:
        Input data structure for a backward-Euler internal-air capacity term used by the time-series driver.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2 and 6.4.7.3
        Table/Equation: Formula (3), internal-air storage term
        Audit ID: EQ-52017-003; CL-52017-023

    Fields:
        specific_heat_capacity_air_j_kgk:
            Type: float
            Unit: J/(kg K)
            Meaning: Specific heat capacity of dry air used in the internal-air storage term.
            Required: yes
            Default: none
            Valid range: > 0
        dry_air_density_kg_m3:
            Type: float
            Unit: kg/m3
            Meaning: Dry-air density used in the internal-air storage term.
            Required: yes
            Default: none
            Valid range: > 0
        internal_air_volume_m3:
            Type: float
            Unit: m3
            Meaning: Internal air volume of the thermal zone.
            Required: yes
            Default: none
            Valid range: > 0
        source_note:
            Type: str
            Unit: dimensionless
            Meaning: Traceability note for the chosen air capacity data.
            Required: no
            Default: empty string
            Valid range: String.

    Validation:
        - All numeric fields shall be finite and strictly positive.
        - No additional furniture or lightweight-partition capacity is included unless the caller explicitly modifies the input quantities.

    Used by:
        - standard_core.hourly_driver.apply_backward_euler_air_capacity_to_air_balance_input_c
        - standard_core.hourly_driver.run_hourly_load_control_time_series_c
    """

    specific_heat_capacity_air_j_kgk: float
    dry_air_density_kg_m3: float
    internal_air_volume_m3: float
    source_note: str = ""


@dataclass(frozen=True)
class HourlyLoadControlTimeStepInput:
    """
    Summary:
        Input data structure for one hourly or subhourly surface-air load-control time step.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2, 6.4.4, 6.4.5.7 and 6.4.7.3
        Table/Equation: Formulae (3), (6), (10) and calculation of internal conditions
        Audit ID: EQ-52017-003; EQ-52017-006; EQ-52017-010; CL-52017-023

    Fields:
        time_index:
            Type: int
            Unit: count
            Meaning: Zero-based time-step index in the supplied sequence.
            Required: yes
            Default: none
            Valid range: >= 0
        timestamp:
            Type: str
            Unit: dimensionless
            Meaning: Optional user-facing timestamp label for reporting.
            Required: no
            Default: empty string
            Valid range: String.
        surface_inputs:
            Type: list[InternalSurfaceBalanceInput]
            Unit: dimensionless
            Meaning: Internal-surface balance inputs for this time interval.
            Required: yes
            Default: none
            Valid range: Non-empty sequence with valid surface rows.
        air_balance_input:
            Type: AirBalanceInput
            Unit: dimensionless
            Meaning: Internal-air balance terms before optional backward-Euler air-capacity augmentation.
            Required: yes
            Default: none
            Valid range: Valid AirBalanceInput.
        load_control_input:
            Type: SensibleLoadControlInput
            Unit: dimensionless
            Meaning: Setpoint-control configuration for this time interval.
            Required: yes
            Default: none
            Valid range: Valid SensibleLoadControlInput.
        previous_air_temperature_c:
            Type: float | None
            Unit: degC
            Meaning: Optional explicit previous-step internal air temperature for the air-capacity term.
            Required: only for explicit_per_step previous-state mode
            Default: None
            Valid range: finite real number or None.
        role:
            Type: str
            Unit: dimensionless
            Meaning: Optional step role for reporting; initialization or actual.
            Required: no
            Default: actual
            Valid range: initialization or actual.
        source_note:
            Type: str
            Unit: dimensionless
            Meaning: Traceability note for the time-step input set.
            Required: no
            Default: empty string
            Valid range: String.

    Validation:
        - The time index shall be non-negative.
        - The role shall be initialization or actual.
        - Surface, air and load-control inputs are validated by their own builders.

    Used by:
        - standard_core.hourly_driver.run_hourly_load_control_time_series_c
    """

    time_index: int
    timestamp: str
    surface_inputs: list[InternalSurfaceBalanceInput]
    air_balance_input: AirBalanceInput
    load_control_input: SensibleLoadControlInput
    previous_air_temperature_c: float | None = None
    role: str = "actual"
    source_note: str = ""


@dataclass(frozen=True)
class HourlyLoadControlTimeSeriesInput:
    """
    Summary:
        Input data structure for a sequence of hourly or subhourly load-control time steps.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.2, 6.4.7.2 and 6.4.7.3
        Table/Equation: Calculation time interval and calculation steps
        Audit ID: CL-52017-018; CL-52017-022; CL-52017-023

    Fields:
        time_interval_s:
            Type: float
            Unit: s
            Meaning: Calculation interval length.
            Required: yes
            Default: none
            Valid range: 0 < value <= 3600
        time_steps:
            Type: list[HourlyLoadControlTimeStepInput]
            Unit: dimensionless
            Meaning: Ordered calculation steps including optional initialization/warm-up steps.
            Required: yes
            Default: none
            Valid range: Non-empty list.
        initialization_step_count:
            Type: int
            Unit: count
            Meaning: Number of leading steps classified as initialization/warm-up when step roles are not explicitly used.
            Required: no
            Default: 0
            Valid range: 0 <= value <= len(time_steps)
        previous_state_mode:
            Type: str
            Unit: dimensionless
            Meaning: Previous-state handling mode for air-capacity terms.
            Required: no
            Default: none
            Valid range: none, carry_forward_solution, or explicit_per_step.
        initial_air_temperature_c:
            Type: float | None
            Unit: degC
            Meaning: Initial internal-air temperature used by carry_forward_solution mode for the first time step.
            Required: only when air_node_capacity is supplied and previous_state_mode is carry_forward_solution
            Default: None
            Valid range: finite real number or None.
        air_node_capacity:
            Type: AirNodeCapacityInput | None
            Unit: dimensionless
            Meaning: Optional internal-air capacity data used to build a backward-Euler storage term.
            Required: no
            Default: None
            Valid range: None or valid AirNodeCapacityInput.
        source_note:
            Type: str
            Unit: dimensionless
            Meaning: Traceability note for the sequence configuration.
            Required: no
            Default: empty string
            Valid range: String.

    Validation:
        - The interval shall be hourly or subhourly.
        - previous_state_mode shall be one of the declared modes.
        - Initialization count shall not exceed the number of steps.

    Used by:
        - standard_core.hourly_driver.run_hourly_load_control_time_series_c
    """

    time_interval_s: float
    time_steps: list[HourlyLoadControlTimeStepInput]
    initialization_step_count: int = 0
    previous_state_mode: str = "none"
    initial_air_temperature_c: float | None = None
    air_node_capacity: AirNodeCapacityInput | None = None
    source_note: str = ""


@dataclass(frozen=True)
class HourlyLoadControlStepResult:
    """
    Summary:
        Result data structure for one hourly or subhourly load-control time step.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.7.3 and 7.1
        Table/Equation: Calculation of internal conditions and report requirement
        Audit ID: CL-52017-023; CL-52017-026

    Fields:
        time_index:
            Type: int
            Unit: count
            Meaning: Time-step index copied from the input.
            Required: yes
            Default: none
            Valid range: >= 0
        timestamp:
            Type: str
            Unit: dimensionless
            Meaning: User-facing timestamp label.
            Required: no
            Default: empty string
            Valid range: String.
        role:
            Type: str
            Unit: dimensionless
            Meaning: Result role, initialization or actual.
            Required: yes
            Default: none
            Valid range: initialization or actual.
        previous_air_temperature_c:
            Type: float | None
            Unit: degC
            Meaning: Previous internal-air temperature used by the optional capacity term.
            Required: no
            Default: None
            Valid range: finite real number or None.
        calculated_air_temperature_c:
            Type: float
            Unit: degC
            Meaning: Solved internal-air temperature at this time step.
            Required: yes
            Default: none
            Valid range: finite real number.
        applied_sensible_load_w:
            Type: float
            Unit: W
            Meaning: Heating/cooling load calculated by the setpoint solver for this interval.
            Required: yes
            Default: none
            Valid range: finite real number.
        limit_status:
            Type: str
            Unit: dimensionless
            Meaning: Load-limit status reported by the setpoint solver.
            Required: yes
            Default: none
            Valid range: String.
        build_result:
            Type: SurfaceAirLoadControlBuildResult
            Unit: dimensionless
            Meaning: Full single-step build/solve result.
            Required: yes
            Default: none
            Valid range: Valid SurfaceAirLoadControlBuildResult.
        notes:
            Type: list[str]
            Unit: dimensionless
            Meaning: Audit notes for previous-state and step classification.
            Required: yes
            Default: none
            Valid range: List of strings.

    Validation:
        - calculated_air_temperature_c and applied_sensible_load_w shall be finite.
        - role shall be initialization or actual.

    Used by:
        - standard_core.hourly_driver.hourly_time_series_step_result_to_dict
        - standard_core.hourly_driver.run_hourly_load_control_time_series_c
    """

    time_index: int
    timestamp: str
    role: str
    previous_air_temperature_c: float | None
    calculated_air_temperature_c: float
    applied_sensible_load_w: float
    limit_status: str
    build_result: SurfaceAirLoadControlBuildResult
    notes: list[str]


@dataclass(frozen=True)
class HourlyLoadControlTimeSeriesResult:
    """
    Summary:
        Result data structure for an hourly or subhourly load-control time-series run.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.2, 6.4.7.2, 6.4.7.3 and 7.1
        Table/Equation: Calculation interval, calculation steps and report requirement
        Audit ID: CL-52017-018; CL-52017-022; CL-52017-023; CL-52017-026

    Fields:
        status:
            Type: str
            Unit: dimensionless
            Meaning: Execution status for the sequence.
            Required: yes
            Default: none
            Valid range: completed_hourly_load_control_time_series.
        time_interval_s:
            Type: float
            Unit: s
            Meaning: Calculation interval used for the run.
            Required: yes
            Default: none
            Valid range: 0 < value <= 3600.
        previous_state_mode:
            Type: str
            Unit: dimensionless
            Meaning: Previous-state handling mode used by the run.
            Required: yes
            Default: none
            Valid range: none, carry_forward_solution, or explicit_per_step.
        initialization_step_results:
            Type: list[HourlyLoadControlStepResult]
            Unit: dimensionless
            Meaning: Warm-up/initialization step results separated from reported actual-period results.
            Required: yes
            Default: none
            Valid range: List.
        actual_time_step_results:
            Type: list[HourlyLoadControlStepResult]
            Unit: dimensionless
            Meaning: Actual calculation-period results.
            Required: yes
            Default: none
            Valid range: List.
        notes:
            Type: list[str]
            Unit: dimensionless
            Meaning: Audit notes for the sequence execution.
            Required: yes
            Default: none
            Valid range: List of strings.

    Validation:
        - Time-step results are partitioned into initialization and actual-period lists.
        - Previous-state mode is reported explicitly.

    Used by:
        - standard_core.hourly_driver.hourly_time_series_result_to_dict
        - standard_core.runner_support.run_case_file
    """

    status: str
    time_interval_s: float
    previous_state_mode: str
    initialization_step_results: list[HourlyLoadControlStepResult]
    actual_time_step_results: list[HourlyLoadControlStepResult]
    notes: list[str]


def apply_backward_euler_air_capacity_to_air_balance_input_c(air_balance_input: AirBalanceInput, capacity_input: AirNodeCapacityInput, time_interval_s: float, previous_air_temperature_c: float) -> AirBalanceInput:
    """
    Summary:
        Add a backward-Euler internal-air storage term to an internal-air balance input.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2 and 6.4.7.3
        Annex: None
        Equation/Table: Formula (3), internal-air capacity term
        Audit ID: EQ-52017-003; CL-52017-023
        Normative status: normative equation with package numerical discretization choice

    Mathematical form:
        C_air*dtheta/dt ≈ K*(theta_t - theta_prev), K = c_a*rho_a*V_a/dt; add -K*theta_t + K*theta_prev to the Formula (3) residual.

    Parameters:
        air_balance_input:
            Type: AirBalanceInput
            Unit: dimensionless
            Meaning: Base internal-air balance terms before the storage contribution.
            Valid range: Valid AirBalanceInput.
            Source: user input or upstream air-term builder
        capacity_input:
            Type: AirNodeCapacityInput
            Unit: dimensionless
            Meaning: Air heat-capacity parameters.
            Valid range: Strictly positive finite numeric fields.
            Source: user input or application standard
        time_interval_s:
            Type: float
            Unit: s
            Meaning: Calculation time interval.
            Valid range: 0 < value <= 3600.
            Source: time-series driver configuration
        previous_air_temperature_c:
            Type: float
            Unit: degC
            Meaning: Internal-air temperature from the previous time step or explicit initial condition.
            Valid range: finite real number.
            Source: previous solved state or explicit input

    Returns:
        Type: AirBalanceInput
        Unit: dimensionless
        Meaning: Air balance input augmented with the linearized backward-Euler storage term.

    Assumptions:
        - The time derivative is discretized by a backward-Euler package choice.
        - Only the air capacity specified in capacity_input is included.

    Sign convention:
        - The added coefficient on current internal-air temperature is negative in the Formula (3) residual.
        - The previous-temperature contribution is added as a known heat-flow term.

    Unit convention:
        - Capacity coefficient is W/K and previous-temperature contribution is W.
        - Celsius temperature differences are used, equivalent to kelvin increments.

    Applicability:
        - Applicable to one hourly or subhourly interval where previous internal-air temperature is known.

    Limitations:
        - Does not include furniture or internal-partition heat capacity unless the caller explicitly includes them in the supplied capacity data.

    Raises:
        ValueError: If any numeric input is non-finite or outside its valid interval.

    Examples:
        >>> a = AirBalanceInput(known_heat_flow_to_air_w=0.0)
        >>> c = AirNodeCapacityInput(1000.0, 1.2, 30.0)
        >>> out = apply_backward_euler_air_capacity_to_air_balance_input_c(a, c, 3600.0, 20.0)
        >>> round(out.known_heat_flow_to_air_w, 6)
        200.0

    Tests:
        Unit tests:
            - tests/test_hourly_time_series_driver.py::test_backward_euler_air_capacity_augments_air_balance_terms
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _validate_air_balance_input(air_balance_input)
    _validate_capacity_input(capacity_input)
    if not _finite(time_interval_s) or time_interval_s <= 0.0 or time_interval_s > 3600.0:
        raise ValueError("time_interval_s must be finite and within hourly/subhourly range 0 < dt <= 3600 s.")
    if not _finite(previous_air_temperature_c):
        raise ValueError("previous_air_temperature_c must be finite.")
    capacity_coefficient_w_k = (
        capacity_input.specific_heat_capacity_air_j_kgk
        * capacity_input.dry_air_density_kg_m3
        * capacity_input.internal_air_volume_m3
        / time_interval_s
    )
    return AirBalanceInput(
        known_heat_flow_to_air_w=air_balance_input.known_heat_flow_to_air_w + capacity_coefficient_w_k * previous_air_temperature_c,
        additional_air_temperature_coefficient_w_k=air_balance_input.additional_air_temperature_coefficient_w_k - capacity_coefficient_w_k,
        air_capacity_heat_flow_w=air_balance_input.air_capacity_heat_flow_w,
        source_note=(air_balance_input.source_note + " | " if air_balance_input.source_note else "")
        + "Backward-Euler Formula (3) internal-air capacity term added by v0.14 time-series driver."
        + (" " + capacity_input.source_note if capacity_input.source_note else ""),
    )


def run_hourly_load_control_time_series_c(time_series_input: HourlyLoadControlTimeSeriesInput) -> HourlyLoadControlTimeSeriesResult:
    """
    Summary:
        Run a sequence of hourly or subhourly surface-air load-control solves with explicit previous-state handling.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.2, 6.4.7.2, 6.4.7.3 and 7.1
        Annex: None
        Equation/Table: Calculation time interval, calculation steps and report requirement
        Audit ID: CL-52017-018; CL-52017-022; CL-52017-023; CL-52017-026
        Normative status: normative procedure support with package driver choice

    Mathematical form:
        for each step: optionally augment Formula (3) with previous-state capacity -> solve v0.12 setpoint load -> store solution -> carry selected state forward.

    Parameters:
        time_series_input:
            Type: HourlyLoadControlTimeSeriesInput
            Unit: dimensionless
            Meaning: Time-series configuration and ordered step inputs.
            Valid range: Valid HourlyLoadControlTimeSeriesInput.
            Source: user input or application-specific preprocessor

    Returns:
        Type: HourlyLoadControlTimeSeriesResult
        Unit: dimensionless
        Meaning: Initialization and actual-period time-step results with solved temperatures and loads.

    Assumptions:
        - Each time step is solved with the v0.12 linear load-control solver.
        - carry_forward_solution mode uses the solved internal-air temperature from the previous step.
        - Initialization/warm-up steps are reported separately and not hidden.

    Sign convention:
        - Positive sensible load is heat supplied to the zone.
        - Negative sensible load represents cooling/extraction under the package sign convention.

    Unit convention:
        - Time interval is seconds, temperatures are Celsius, heat flows are W.
        - No hidden unit conversion is performed.

    Applicability:
        - Applicable to auditable hourly/subhourly driver tests and simple time-series demonstrations using already prepared surface-air terms.

    Limitations:
        - Does not derive schedules, airflow rates, surface coefficients, conduction previous-node states, nonlinear radiosity iteration, HVAC equipment behavior, ISO 13370 ground coupling, or multi-zone coupling.

    Raises:
        ValueError: If the sequence configuration, previous-state mode, time interval or any step result is invalid.

    Examples:
        >>> s = [InternalSurfaceBalanceInput(1, 10.0, 2.0, 1.0, -20.0)]
        >>> a = AirBalanceInput(known_heat_flow_to_air_w=500.0, additional_air_temperature_coefficient_w_k=-50.0)
        >>> c = SensibleLoadControlInput('air_temperature', 20.0, 1.0, 0.0)
        >>> step = HourlyLoadControlTimeStepInput(0, 'h0', s, a, c)
        >>> result = run_hourly_load_control_time_series_c(HourlyLoadControlTimeSeriesInput(3600.0, [step]))
        >>> len(result.actual_time_step_results)
        1

    Tests:
        Unit tests:
            - tests/test_hourly_time_series_driver.py::test_hourly_driver_separates_initialization_and_actual_steps
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _validate_time_series_input(time_series_input)
    previous_air_temperature_c = time_series_input.initial_air_temperature_c
    initialization_results: list[HourlyLoadControlStepResult] = []
    actual_results: list[HourlyLoadControlStepResult] = []

    for position, step in enumerate(time_series_input.time_steps):
        _validate_step_input(step)
        role = _resolve_step_role(step, position, time_series_input.initialization_step_count)
        previous_for_capacity = _resolve_previous_air_temperature(time_series_input, step, previous_air_temperature_c)
        air_input = step.air_balance_input
        notes = [step.source_note] if step.source_note else []
        if time_series_input.air_node_capacity is not None:
            air_input = apply_backward_euler_air_capacity_to_air_balance_input_c(
                step.air_balance_input,
                time_series_input.air_node_capacity,
                time_series_input.time_interval_s,
                previous_for_capacity,
            )
            notes.append("Previous-state internal-air capacity term was applied explicitly for this step.")
        else:
            notes.append("No internal-air capacity previous-state term was applied for this step.")

        build_result = build_surface_air_system_with_load_control_c(step.surface_inputs, air_input, step.load_control_input)
        payload = surface_air_load_control_build_result_to_dict(build_result)
        solution = payload["load_control"]["final_solution"]
        temperature_by_label = solution["temperature_by_label"]
        calculated_air_temperature_c = float(temperature_by_label["theta_int_a_c"])
        applied_sensible_load_w = float(payload["load_control"]["applied_sensible_load_w"])
        if not _finite(calculated_air_temperature_c) or not _finite(applied_sensible_load_w):
            raise ValueError("Time-step solve produced non-finite air temperature or sensible load.")
        step_result = HourlyLoadControlStepResult(
            time_index=step.time_index,
            timestamp=step.timestamp,
            role=role,
            previous_air_temperature_c=previous_for_capacity if time_series_input.air_node_capacity is not None else None,
            calculated_air_temperature_c=calculated_air_temperature_c,
            applied_sensible_load_w=applied_sensible_load_w,
            limit_status=str(payload["load_control"]["limit_status"]),
            build_result=build_result,
            notes=notes,
        )
        if role == "initialization":
            initialization_results.append(step_result)
        else:
            actual_results.append(step_result)
        if time_series_input.previous_state_mode == "carry_forward_solution":
            previous_air_temperature_c = calculated_air_temperature_c

    return HourlyLoadControlTimeSeriesResult(
        status="completed_hourly_load_control_time_series",
        time_interval_s=float(time_series_input.time_interval_s),
        previous_state_mode=time_series_input.previous_state_mode,
        initialization_step_results=initialization_results,
        actual_time_step_results=actual_results,
        notes=[
            "Initialization/warm-up steps are reported separately from actual-period steps.",
            "The driver reuses the v0.12 single-step load-control solver and does not hide time-series assumptions.",
        ],
    )


def hourly_time_series_step_result_to_dict(result: HourlyLoadControlStepResult) -> dict[str, Any]:
    """
    Summary:
        Serialize one hourly/subhourly time-step result to a JSON-compatible dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement
        Audit ID: CL-52017-026
        Normative status: normative report support

    Mathematical form:
        HourlyLoadControlStepResult -> dict

    Parameters:
        result:
            Type: HourlyLoadControlStepResult
            Unit: dimensionless
            Meaning: Time-step result to serialize.
            Valid range: Valid HourlyLoadControlStepResult.
            Source: standard_core.hourly_driver.run_hourly_load_control_time_series_c

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-compatible time-step result payload.

    Assumptions:
        - The nested single-step build result is serialized by the v0.12 load-control serializer.

    Sign convention:
        - Heat-flow signs are preserved from the nested load-control result.

    Unit convention:
        - Numeric values keep their stored units; no conversion is performed.

    Applicability:
        - Use in runners and reports for v0.14 time-series examples.

    Limitations:
        - Does not reduce or aggregate hourly loads into energy totals.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> s = [InternalSurfaceBalanceInput(1, 10.0, 2.0, 1.0, -20.0)]
        >>> a = AirBalanceInput(known_heat_flow_to_air_w=500.0, additional_air_temperature_coefficient_w_k=-50.0)
        >>> c = SensibleLoadControlInput('air_temperature', 20.0, 1.0, 0.0)
        >>> step = HourlyLoadControlTimeStepInput(0, 'h0', s, a, c)
        >>> r = run_hourly_load_control_time_series_c(HourlyLoadControlTimeSeriesInput(3600.0, [step]))
        >>> hourly_time_series_step_result_to_dict(r.actual_time_step_results[0])['time_index']
        0

    Tests:
        Unit tests:
            - tests/test_hourly_time_series_driver.py::test_hourly_driver_serialization_contains_step_payloads
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return {
        "time_index": result.time_index,
        "timestamp": result.timestamp,
        "role": result.role,
        "previous_air_temperature_c": result.previous_air_temperature_c,
        "calculated_air_temperature_c": result.calculated_air_temperature_c,
        "applied_sensible_load_w": result.applied_sensible_load_w,
        "limit_status": result.limit_status,
        "build_result": surface_air_load_control_build_result_to_dict(result.build_result),
        "notes": list(result.notes),
    }


def hourly_time_series_result_to_dict(result: HourlyLoadControlTimeSeriesResult) -> dict[str, Any]:
    """
    Summary:
        Serialize an hourly/subhourly time-series result to a JSON-compatible dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement
        Audit ID: CL-52017-026
        Normative status: normative report support

    Mathematical form:
        HourlyLoadControlTimeSeriesResult -> dict

    Parameters:
        result:
            Type: HourlyLoadControlTimeSeriesResult
            Unit: dimensionless
            Meaning: Time-series result to serialize.
            Valid range: Valid HourlyLoadControlTimeSeriesResult.
            Source: standard_core.hourly_driver.run_hourly_load_control_time_series_c

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-compatible sequence result payload.

    Assumptions:
        - Initialization and actual-period results are kept separate.

    Sign convention:
        - Heat-flow signs are preserved from the nested time-step results.

    Unit convention:
        - Numeric values keep their stored units; no conversion is performed.

    Applicability:
        - Use in run_case.py outputs and final reports for v0.14.

    Limitations:
        - Does not compute annual/monthly aggregates or convert W to kWh.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> s = [InternalSurfaceBalanceInput(1, 10.0, 2.0, 1.0, -20.0)]
        >>> a = AirBalanceInput(known_heat_flow_to_air_w=500.0, additional_air_temperature_coefficient_w_k=-50.0)
        >>> c = SensibleLoadControlInput('air_temperature', 20.0, 1.0, 0.0)
        >>> step = HourlyLoadControlTimeStepInput(0, 'h0', s, a, c)
        >>> r = run_hourly_load_control_time_series_c(HourlyLoadControlTimeSeriesInput(3600.0, [step]))
        >>> hourly_time_series_result_to_dict(r)['actual_step_count']
        1

    Tests:
        Unit tests:
            - tests/test_hourly_time_series_driver.py::test_hourly_driver_serialization_contains_step_payloads
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    initialization = [hourly_time_series_step_result_to_dict(item) for item in result.initialization_step_results]
    actual = [hourly_time_series_step_result_to_dict(item) for item in result.actual_time_step_results]
    return {
        "status": result.status,
        "time_interval_s": result.time_interval_s,
        "previous_state_mode": result.previous_state_mode,
        "initialization_step_count": len(initialization),
        "actual_step_count": len(actual),
        "initialization_step_results": initialization,
        "actual_time_step_results": actual,
        "notes": list(result.notes),
    }


def _finite(value: float | int | None) -> bool:
    return value is not None and isfinite(float(value))


def _validate_air_balance_input(air_balance_input: AirBalanceInput) -> None:
    if not _finite(air_balance_input.known_heat_flow_to_air_w):
        raise ValueError("known_heat_flow_to_air_w must be finite.")
    if not _finite(air_balance_input.additional_air_temperature_coefficient_w_k):
        raise ValueError("additional_air_temperature_coefficient_w_k must be finite.")
    if not _finite(air_balance_input.air_capacity_heat_flow_w):
        raise ValueError("air_capacity_heat_flow_w must be finite.")


def _validate_capacity_input(capacity_input: AirNodeCapacityInput) -> None:
    if not _finite(capacity_input.specific_heat_capacity_air_j_kgk) or capacity_input.specific_heat_capacity_air_j_kgk <= 0.0:
        raise ValueError("specific_heat_capacity_air_j_kgk must be finite and > 0.")
    if not _finite(capacity_input.dry_air_density_kg_m3) or capacity_input.dry_air_density_kg_m3 <= 0.0:
        raise ValueError("dry_air_density_kg_m3 must be finite and > 0.")
    if not _finite(capacity_input.internal_air_volume_m3) or capacity_input.internal_air_volume_m3 <= 0.0:
        raise ValueError("internal_air_volume_m3 must be finite and > 0.")


def _validate_step_input(step: HourlyLoadControlTimeStepInput) -> None:
    if not isinstance(step.time_index, int) or step.time_index < 0:
        raise ValueError("time_index must be a non-negative integer.")
    if step.role not in {"initialization", "actual"}:
        raise ValueError("step role must be 'initialization' or 'actual'.")
    if step.previous_air_temperature_c is not None and not _finite(step.previous_air_temperature_c):
        raise ValueError("previous_air_temperature_c must be finite when supplied.")
    if not step.surface_inputs:
        raise ValueError("surface_inputs must not be empty.")


def _validate_time_series_input(time_series_input: HourlyLoadControlTimeSeriesInput) -> None:
    if not _finite(time_series_input.time_interval_s) or time_series_input.time_interval_s <= 0.0 or time_series_input.time_interval_s > 3600.0:
        raise ValueError("time_interval_s must be finite and within hourly/subhourly range 0 < dt <= 3600 s.")
    if not time_series_input.time_steps:
        raise ValueError("time_steps must not be empty.")
    if not isinstance(time_series_input.initialization_step_count, int) or time_series_input.initialization_step_count < 0:
        raise ValueError("initialization_step_count must be a non-negative integer.")
    if time_series_input.initialization_step_count > len(time_series_input.time_steps):
        raise ValueError("initialization_step_count cannot exceed number of time steps.")
    if time_series_input.previous_state_mode not in {"none", "carry_forward_solution", "explicit_per_step"}:
        raise ValueError("previous_state_mode must be none, carry_forward_solution or explicit_per_step.")
    if time_series_input.air_node_capacity is not None:
        _validate_capacity_input(time_series_input.air_node_capacity)
        if time_series_input.previous_state_mode == "none":
            raise ValueError("air_node_capacity requires previous_state_mode carry_forward_solution or explicit_per_step.")
        if time_series_input.previous_state_mode == "carry_forward_solution" and not _finite(time_series_input.initial_air_temperature_c):
            raise ValueError("carry_forward_solution mode with air_node_capacity requires finite initial_air_temperature_c.")


def _resolve_step_role(step: HourlyLoadControlTimeStepInput, position: int, initialization_step_count: int) -> str:
    if step.role == "initialization":
        return "initialization"
    if position < initialization_step_count:
        return "initialization"
    return "actual"


def _resolve_previous_air_temperature(time_series_input: HourlyLoadControlTimeSeriesInput, step: HourlyLoadControlTimeStepInput, carried_previous_air_temperature_c: float | None) -> float:
    if time_series_input.air_node_capacity is None:
        return 0.0
    if time_series_input.previous_state_mode == "explicit_per_step":
        if step.previous_air_temperature_c is None or not _finite(step.previous_air_temperature_c):
            raise ValueError("explicit_per_step mode requires previous_air_temperature_c for every step.")
        return float(step.previous_air_temperature_c)
    if time_series_input.previous_state_mode == "carry_forward_solution":
        if not _finite(carried_previous_air_temperature_c):
            raise ValueError("carry_forward_solution mode requires finite carried previous air temperature.")
        return float(carried_previous_air_temperature_c)
    raise ValueError("air capacity previous state requested with invalid previous_state_mode.")
