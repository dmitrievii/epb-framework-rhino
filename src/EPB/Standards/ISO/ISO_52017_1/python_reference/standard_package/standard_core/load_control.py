"""Sensible heating/cooling load-control helpers for ISO 52017-1 Formulae (1), (2), (3), (4), (6) and (10)."""

from __future__ import annotations

from dataclasses import dataclass
from math import isfinite
from typing import Any

from .coefficient_builder import (
    AirBalanceInput,
    InternalSurfaceBalanceInput,
    SurfaceAirCoefficientBuildResult,
    build_and_optionally_solve_surface_air_global_balance_c,
    surface_air_build_result_to_dict,
)
from .temperatures import mean_radiant_temperature_c, operative_temperature_c


@dataclass(frozen=True)
class SensibleLoadControlInput:
    """
    Summary:
        Input data structure for solving the sensible load required to hold an air or operative temperature setpoint.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.1, 6.4.3.2, 6.4.3.3, 6.4.4 and 6.4.5.7
        Table/Equation: Formulae (1), (2), (3), (4), (6) and (10)
        Audit ID: EQ-52017-001; EQ-52017-002; EQ-52017-003; EQ-52017-004; EQ-52017-006; EQ-52017-010

    Fields:
        target_type:
            Type: str
            Unit: dimensionless
            Meaning: Controlled quantity identifier, either air_temperature or operative_temperature.
            Required: yes
            Default: none
            Valid range: air_temperature or operative_temperature.
        setpoint_temperature_c:
            Type: float
            Unit: degC
            Meaning: Target temperature to be held by the calculated sensible load.
            Required: yes
            Default: none
            Valid range: finite real number.
        convective_fraction:
            Type: float
            Unit: dimensionless
            Meaning: Fraction of total sensible load inserted into the internal-air balance of Formula (3).
            Required: yes
            Default: none
            Valid range: 0 <= value <= 1.
        radiative_fraction:
            Type: float
            Unit: dimensionless
            Meaning: Fraction of total sensible load inserted uniformly into internal-surface balance rows using Formula (6).
            Required: yes
            Default: none
            Valid range: 0 <= value <= 1 and convective_fraction + radiative_fraction = 1 within tolerance.
        operative_air_fraction:
            Type: float | None
            Unit: dimensionless
            Meaning: Air-temperature fraction used by Formula (1) for operative-temperature control.
            Required: only for operative_temperature target
            Default: None
            Valid range: None for air_temperature target or 0 <= value <= 1 for operative_temperature target.
        minimum_sensible_load_w:
            Type: float | None
            Unit: W
            Meaning: Optional lower load limit; negative values normally represent cooling extraction.
            Required: no
            Default: None
            Valid range: finite real number or None.
        maximum_sensible_load_w:
            Type: float | None
            Unit: W
            Meaning: Optional upper load limit; positive values normally represent heating supply.
            Required: no
            Default: None
            Valid range: finite real number or None.
        source_note:
            Type: str
            Unit: dimensionless
            Meaning: Traceability note for setpoint, split fractions and limits.
            Required: no
            Default: empty string
            Valid range: String.

    Validation:
        - target_type shall be air_temperature or operative_temperature.
        - Split fractions shall be finite, bounded and sum to one.
        - Operative-temperature control shall provide an explicit operative_air_fraction.
        - Load limits, if both supplied, shall satisfy minimum <= maximum.

    Used by:
        - standard_core.load_control.solve_sensible_load_for_setpoint_c
        - standard_core.load_control.build_surface_air_system_with_load_control_c
    """

    target_type: str
    setpoint_temperature_c: float
    convective_fraction: float
    radiative_fraction: float
    operative_air_fraction: float | None = None
    minimum_sensible_load_w: float | None = None
    maximum_sensible_load_w: float | None = None
    source_note: str = ""


@dataclass(frozen=True)
class SensibleLoadApplicationResult:
    """
    Summary:
        Result data structure for applying one prescribed sensible load to surface and air balance inputs.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2, 6.4.3.3 and 6.4.5.7
        Table/Equation: Formulae (3), (4) and (6)
        Audit ID: EQ-52017-003; EQ-52017-004; EQ-52017-006

    Fields:
        sensible_load_w:
            Type: float
            Unit: W
            Meaning: Total sensible load applied to the balance inputs.
            Required: yes
            Default: none
            Valid range: finite real number.
        convective_component_w:
            Type: float
            Unit: W
            Meaning: Convective load component added to the internal-air balance.
            Required: yes
            Default: none
            Valid range: finite real number.
        radiative_component_w:
            Type: float
            Unit: W
            Meaning: Radiative load component distributed over internal surfaces.
            Required: yes
            Default: none
            Valid range: finite real number.
        radiative_heat_flux_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Uniform surface heat-flux-density contribution from Formula (6).
            Required: yes
            Default: none
            Valid range: finite real number.
        augmented_surface_inputs:
            Type: list[InternalSurfaceBalanceInput]
            Unit: dimensionless
            Meaning: Surface inputs after adding the radiative load component.
            Required: yes
            Default: none
            Valid range: Non-empty list.
        augmented_air_balance_input:
            Type: AirBalanceInput
            Unit: dimensionless
            Meaning: Air input after adding the convective load component.
            Required: yes
            Default: none
            Valid range: Valid AirBalanceInput.
        notes:
            Type: list[str]
            Unit: dimensionless
            Meaning: Traceability notes for load insertion.
            Required: yes
            Default: none
            Valid range: List of strings.

    Validation:
        - The augmented inputs shall preserve all pre-existing terms and add only the requested load split.
        - The total surface area shall be positive when radiative_fraction is non-zero.

    Used by:
        - standard_core.load_control.apply_sensible_load_to_surface_air_inputs_c
        - standard_core.load_control.solve_sensible_load_for_setpoint_c
    """

    sensible_load_w: float
    convective_component_w: float
    radiative_component_w: float
    radiative_heat_flux_w_m2: float
    augmented_surface_inputs: list[InternalSurfaceBalanceInput]
    augmented_air_balance_input: AirBalanceInput
    notes: list[str]


@dataclass(frozen=True)
class SensibleLoadControlResult:
    """
    Summary:
        Result data structure for a response-factor sensible-load setpoint solve.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.1, 6.4.4 and 6.4.5.7
        Table/Equation: Formulae (1), (2), (6) and (10)
        Audit ID: EQ-52017-001; EQ-52017-002; EQ-52017-006; EQ-52017-010

    Fields:
        control_input:
            Type: SensibleLoadControlInput
            Unit: dimensionless
            Meaning: Control configuration used for the solve.
            Required: yes
            Default: none
            Valid range: Valid SensibleLoadControlInput.
        unconstrained_sensible_load_w:
            Type: float
            Unit: W
            Meaning: Load calculated before optional minimum/maximum limits are applied.
            Required: yes
            Default: none
            Valid range: finite real number.
        applied_sensible_load_w:
            Type: float
            Unit: W
            Meaning: Load actually applied after optional limits.
            Required: yes
            Default: none
            Valid range: finite real number.
        limit_status:
            Type: str
            Unit: dimensionless
            Meaning: Whether no limit, lower limit or upper limit controlled the applied load.
            Required: yes
            Default: none
            Valid range: unconstrained, clipped_to_minimum or clipped_to_maximum.
        base_target_temperature_c:
            Type: float
            Unit: degC
            Meaning: Controlled temperature without additional load.
            Required: yes
            Default: none
            Valid range: finite real number.
        target_temperature_response_per_w_k_w:
            Type: float
            Unit: K/W
            Meaning: Linear response of the controlled temperature to one watt of sensible load.
            Required: yes
            Default: none
            Valid range: finite non-zero real number.
        final_target_temperature_c:
            Type: float
            Unit: degC
            Meaning: Controlled temperature after applying the calculated or clipped sensible load.
            Required: yes
            Default: none
            Valid range: finite real number.
        base_solution:
            Type: dict[str, Any]
            Unit: dimensionless
            Meaning: JSON-serializable base Formula (10) solution payload.
            Required: yes
            Default: none
            Valid range: Dictionary with labels and temperatures.
        unit_load_solution:
            Type: dict[str, Any]
            Unit: dimensionless
            Meaning: JSON-serializable one-watt-load Formula (10) solution payload.
            Required: yes
            Default: none
            Valid range: Dictionary with labels and temperatures.
        final_solution:
            Type: dict[str, Any]
            Unit: dimensionless
            Meaning: JSON-serializable final Formula (10) solution payload.
            Required: yes
            Default: none
            Valid range: Dictionary with labels, temperatures and residuals.
        final_load_application:
            Type: SensibleLoadApplicationResult
            Unit: dimensionless
            Meaning: Load insertion details for the final applied load.
            Required: yes
            Default: none
            Valid range: Valid SensibleLoadApplicationResult.
        notes:
            Type: list[str]
            Unit: dimensionless
            Meaning: Traceability and limitation notes.
            Required: yes
            Default: none
            Valid range: List of strings.

    Validation:
        - target_temperature_response_per_w_k_w shall be finite and non-zero.
        - final_solution shall be produced by the audited Formula (10) surface-air builder.
        - Load limits are reported explicitly and never hidden.

    Used by:
        - standard_core.load_control.solve_sensible_load_for_setpoint_c
        - standard_core.load_control.sensible_load_control_result_to_dict
    """

    control_input: SensibleLoadControlInput
    unconstrained_sensible_load_w: float
    applied_sensible_load_w: float
    limit_status: str
    base_target_temperature_c: float
    target_temperature_response_per_w_k_w: float
    final_target_temperature_c: float
    base_solution: dict[str, Any]
    unit_load_solution: dict[str, Any]
    final_solution: dict[str, Any]
    final_load_application: SensibleLoadApplicationResult
    notes: list[str]


@dataclass(frozen=True)
class SurfaceAirLoadControlBuildResult:
    """
    Summary:
        Result data structure for a Formula (10) surface-air system solved with an explicit sensible-load setpoint controller.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.1, 6.4.3.2, 6.4.3.3, 6.4.4 and 6.4.5.7
        Table/Equation: Formulae (1), (2), (3), (4), (6) and (10)
        Audit ID: EQ-52017-001; EQ-52017-002; EQ-52017-003; EQ-52017-004; EQ-52017-006; EQ-52017-010

    Fields:
        load_control:
            Type: SensibleLoadControlResult
            Unit: dimensionless
            Meaning: Setpoint-solve result with load, target response and solution details.
            Required: yes
            Default: none
            Valid range: Valid SensibleLoadControlResult.
        surface_air_result:
            Type: SurfaceAirCoefficientBuildResult
            Unit: dimensionless
            Meaning: Final Formula (10) surface-air build result using the applied load.
            Required: yes
            Default: none
            Valid range: Valid SurfaceAirCoefficientBuildResult.
        notes:
            Type: list[str]
            Unit: dimensionless
            Meaning: Build-level traceability notes.
            Required: yes
            Default: none
            Valid range: List of strings.

    Validation:
        - surface_air_result shall correspond to the final load reported in load_control.
        - The result shall not imply that HVAC-system sizing, control hysteresis or iteration algorithms are implemented.

    Used by:
        - standard_core.load_control.build_surface_air_system_with_load_control_c
        - standard_core.runner_support.run_case_file
    """

    load_control: SensibleLoadControlResult
    surface_air_result: SurfaceAirCoefficientBuildResult
    notes: list[str]


def apply_sensible_load_to_surface_air_inputs_c(surface_inputs: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...], air_balance_input: AirBalanceInput, control_input: SensibleLoadControlInput, sensible_load_w: float) -> SensibleLoadApplicationResult:
    """
    Summary:
        Insert a prescribed sensible load into Formula (3) and Formula (4) surface-air input terms.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2, 6.4.3.3 and 6.4.5.7
        Annex: None
        Equation/Table: Formulae (3), (4) and (6)
        Audit ID: EQ-52017-003; EQ-52017-004; EQ-52017-006
        Normative status: normative procedure support

    Mathematical form:
        Phi_c = f_c Phi_HC; q_r = f_r Phi_HC / sum(A_j); add Phi_c to air known term and q_r to each surface known-flux term

    Parameters:
        surface_inputs:
            Type: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...]
            Unit: dimensionless
            Meaning: Internal-surface balance inputs before the sensible-load contribution.
            Valid range: Non-empty sequence with positive total area.
            Source: surface-air coefficient builder or upstream physical-term builders
        air_balance_input:
            Type: AirBalanceInput
            Unit: dimensionless
            Meaning: Internal-air balance input before the sensible-load contribution.
            Valid range: Valid AirBalanceInput instance.
            Source: user input or upstream air-term builder
        control_input:
            Type: SensibleLoadControlInput
            Unit: dimensionless
            Meaning: Load split and setpoint-control configuration.
            Valid range: Valid SensibleLoadControlInput instance.
            Source: user/application-standard input
        sensible_load_w:
            Type: float
            Unit: W
            Meaning: Sensible load to apply; positive means heat supplied to the zone in the package sign convention.
            Valid range: finite real number.
            Source: prescribed value, unit-response solve, or setpoint solver

    Returns:
        Type: SensibleLoadApplicationResult
        Unit: dimensionless
        Meaning: Augmented surface and air inputs plus split/load audit details.

    Assumptions:
        - The radiative load component follows the uniform surface distribution represented by Formula (6).
        - The convective/radiative split is provided explicitly and is not guessed by the package.

    Sign convention:
        - Positive sensible_load_w is positive to the internal zone balance.
        - Negative sensible_load_w represents cooling/extraction under the same linear sign convention.

    Unit convention:
        - Load inputs are W and surface radiative density is W/m2.
        - No hidden conversion between time-integrated energy and heat flow is applied.

    Applicability:
        - Applicable to one linearized calculation interval where the surface-air coefficient matrix is fixed for base and loaded solves.

    Limitations:
        - Does not model HVAC equipment, control hysteresis, system power limits beyond optional load clipping, or nonlinear relinearization.

    Raises:
        ValueError: If the control input, load, surface sequence or total area is invalid.

    Examples:
        >>> s = [InternalSurfaceBalanceInput(1, 10.0, 2.0)]
        >>> c = SensibleLoadControlInput('air_temperature', 20.0, 0.8, 0.2)
        >>> apply_sensible_load_to_surface_air_inputs_c(s, AirBalanceInput(), c, 100.0).convective_component_w
        80.0

    Tests:
        Unit tests:
            - tests/test_load_control.py::test_apply_sensible_load_splits_convective_and_radiative_terms
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    surfaces = list(surface_inputs)
    _validate_control_input(control_input)
    _validate_surfaces(surfaces)
    if not isfinite(sensible_load_w):
        raise ValueError("sensible_load_w must be finite.")
    if not _finite_air_balance(air_balance_input):
        raise ValueError("air_balance_input numeric fields must be finite.")
    total_area_m2 = sum(item.area_m2 for item in surfaces)
    convective_component_w = control_input.convective_fraction * sensible_load_w
    radiative_component_w = control_input.radiative_fraction * sensible_load_w
    radiative_heat_flux_w_m2 = radiative_component_w / total_area_m2
    augmented_surfaces = [
        InternalSurfaceBalanceInput(
            surface_index=item.surface_index,
            area_m2=item.area_m2,
            convective_coefficient_w_m2k=item.convective_coefficient_w_m2k,
            additional_surface_temperature_coefficient_w_m2k=item.additional_surface_temperature_coefficient_w_m2k,
            known_heat_flux_to_surface_w_m2=item.known_heat_flux_to_surface_w_m2 + radiative_heat_flux_w_m2,
            source_note=(item.source_note + " | " if item.source_note else "") + "Formula (6) sensible-load radiative component added uniformly by v0.12 load-control builder.",
        )
        for item in surfaces
    ]
    augmented_air = AirBalanceInput(
        known_heat_flow_to_air_w=air_balance_input.known_heat_flow_to_air_w + convective_component_w,
        additional_air_temperature_coefficient_w_k=air_balance_input.additional_air_temperature_coefficient_w_k,
        air_capacity_heat_flow_w=air_balance_input.air_capacity_heat_flow_w,
        source_note=(air_balance_input.source_note + " | " if air_balance_input.source_note else "") + "Formula (3) sensible-load convective component added by v0.12 load-control builder.",
    )
    return SensibleLoadApplicationResult(
        sensible_load_w=float(sensible_load_w),
        convective_component_w=convective_component_w,
        radiative_component_w=radiative_component_w,
        radiative_heat_flux_w_m2=radiative_heat_flux_w_m2,
        augmented_surface_inputs=augmented_surfaces,
        augmented_air_balance_input=augmented_air,
        notes=[
            "Sensible load split was supplied explicitly; no hidden default split was used.",
            "Radiative sensible-load density follows Formula (6) as total radiative load divided by total internal surface area.",
        ],
    )


def solve_sensible_load_for_setpoint_c(surface_inputs: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...], air_balance_input: AirBalanceInput, control_input: SensibleLoadControlInput) -> SensibleLoadControlResult:
    """
    Summary:
        Calculate the sensible load required to hold a prescribed air or operative temperature setpoint.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.1, 6.4.3.2, 6.4.3.3, 6.4.4 and 6.4.5.7
        Annex: None
        Equation/Table: Formulae (1), (2), (3), (4), (6) and (10)
        Audit ID: EQ-52017-001; EQ-52017-002; EQ-52017-003; EQ-52017-004; EQ-52017-006; EQ-52017-010
        Normative status: normative procedure support with package numerical choice

    Mathematical form:
        solve base system; solve unit-load system; Phi = (theta_set - theta_base) / (theta_unit - theta_base)

    Parameters:
        surface_inputs:
            Type: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...]
            Unit: dimensionless
            Meaning: Internal-surface balance inputs excluding the unknown sensible-load contribution.
            Valid range: Non-empty sequence with positive total area and stable linear system.
            Source: user input or upstream builders
        air_balance_input:
            Type: AirBalanceInput
            Unit: dimensionless
            Meaning: Internal-air balance input excluding the unknown sensible-load contribution.
            Valid range: Valid AirBalanceInput and stable linear system.
            Source: user input or upstream builders
        control_input:
            Type: SensibleLoadControlInput
            Unit: dimensionless
            Meaning: Target setpoint, target type, load split and optional bounds.
            Valid range: Valid SensibleLoadControlInput.
            Source: user/application-standard input

    Returns:
        Type: SensibleLoadControlResult
        Unit: dimensionless
        Meaning: Unconstrained and applied sensible load, response factor, target temperatures and solution payloads.

    Assumptions:
        - The coefficient matrix is unchanged between base, unit-load and final-load solves.
        - The load-control method is a transparent linear response solve for one time interval.

    Sign convention:
        - Positive calculated load is heat supplied to the zone.
        - Negative calculated load is cooling/extraction under the package heat-flow convention.

    Unit convention:
        - Setpoints and solved temperatures are Celsius.
        - Load is W and response is K/W.

    Applicability:
        - Applicable to one linearized hourly or subhourly interval where a surface-air balance system is solvable.

    Limitations:
        - Does not implement thermostat deadbands, part-load equipment curves, nonlinear iteration, radiant system geometry, or application-standard control policies.

    Raises:
        ValueError: If the control target is invalid, the system is singular, or the setpoint response per watt is zero.

    Examples:
        >>> s = [InternalSurfaceBalanceInput(1, 10.0, 2.0, 1.0, -20.0)]
        >>> a = AirBalanceInput(known_heat_flow_to_air_w=500.0, additional_air_temperature_coefficient_w_k=-50.0)
        >>> c = SensibleLoadControlInput('air_temperature', 20.0, 1.0, 0.0)
        >>> round(solve_sensible_load_for_setpoint_c(s, a, c).final_target_temperature_c, 6)
        20.0

    Tests:
        Unit tests:
            - tests/test_load_control.py::test_solve_air_temperature_setpoint_load_hits_target
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    surfaces = list(surface_inputs)
    _validate_control_input(control_input)
    _validate_surfaces(surfaces)
    base_result = build_and_optionally_solve_surface_air_global_balance_c(surfaces, air_balance_input, True)
    base_payload = surface_air_build_result_to_dict(base_result)["solution"]
    base_target = _target_temperature_from_solution_payload(base_payload, surfaces, control_input)

    unit_application = apply_sensible_load_to_surface_air_inputs_c(surfaces, air_balance_input, control_input, 1.0)
    unit_result = build_and_optionally_solve_surface_air_global_balance_c(unit_application.augmented_surface_inputs, unit_application.augmented_air_balance_input, True)
    unit_payload = surface_air_build_result_to_dict(unit_result)["solution"]
    unit_target = _target_temperature_from_solution_payload(unit_payload, surfaces, control_input)
    response_per_w = unit_target - base_target
    if not isfinite(response_per_w) or abs(response_per_w) <= 1.0e-12:
        raise ValueError("The controlled temperature has zero or non-finite response to sensible load.")

    unconstrained_load_w = (control_input.setpoint_temperature_c - base_target) / response_per_w
    applied_load_w, limit_status = _apply_load_limits(unconstrained_load_w, control_input)
    final_application = apply_sensible_load_to_surface_air_inputs_c(surfaces, air_balance_input, control_input, applied_load_w)
    final_result = build_and_optionally_solve_surface_air_global_balance_c(final_application.augmented_surface_inputs, final_application.augmented_air_balance_input, True)
    final_payload = surface_air_build_result_to_dict(final_result)["solution"]
    final_target = _target_temperature_from_solution_payload(final_payload, surfaces, control_input)
    return SensibleLoadControlResult(
        control_input=control_input,
        unconstrained_sensible_load_w=unconstrained_load_w,
        applied_sensible_load_w=applied_load_w,
        limit_status=limit_status,
        base_target_temperature_c=base_target,
        target_temperature_response_per_w_k_w=response_per_w,
        final_target_temperature_c=final_target,
        base_solution=base_payload,
        unit_load_solution=unit_payload,
        final_solution=final_payload,
        final_load_application=final_application,
        notes=[
            "The load was calculated by a linear response-factor solve over the already assembled surface-air balance system.",
            "The standard leaves load-control solution techniques to application-specific procedures; this package reports the numerical choice explicitly.",
        ],
    )


def build_surface_air_system_with_load_control_c(surface_inputs: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...], air_balance_input: AirBalanceInput, control_input: SensibleLoadControlInput) -> SurfaceAirLoadControlBuildResult:
    """
    Summary:
        Build and solve a Formula (10) surface-air system with a calculated sensible load for a setpoint.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.1, 6.4.3.2, 6.4.3.3, 6.4.4 and 6.4.5.7
        Annex: None
        Equation/Table: Formulae (1), (2), (3), (4), (6) and (10)
        Audit ID: EQ-52017-001; EQ-52017-002; EQ-52017-003; EQ-52017-004; EQ-52017-006; EQ-52017-010
        Normative status: normative procedure support with package numerical choice

    Mathematical form:
        load-control result -> apply final load -> build and solve Formula (10) surface-air system

    Parameters:
        surface_inputs:
            Type: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...]
            Unit: dimensionless
            Meaning: Surface balance inputs without unknown sensible-load contribution.
            Valid range: Non-empty sequence with positive total area.
            Source: user input or upstream builders
        air_balance_input:
            Type: AirBalanceInput
            Unit: dimensionless
            Meaning: Air balance input without unknown sensible-load contribution.
            Valid range: Valid AirBalanceInput.
            Source: user input or upstream builders
        control_input:
            Type: SensibleLoadControlInput
            Unit: dimensionless
            Meaning: Setpoint-control target, split fractions and optional limits.
            Valid range: Valid SensibleLoadControlInput.
            Source: user/application-standard input

    Returns:
        Type: SurfaceAirLoadControlBuildResult
        Unit: dimensionless
        Meaning: Load-control result plus final surface-air system and solution.

    Assumptions:
        - The final Formula (10) system uses the calculated or clipped load from the response solve.
        - The caller controls the physical meaning of limits and setpoints.

    Sign convention:
        - Positive sensible load is heat supplied to the zone; negative load is cooling/extraction.
        - The returned Formula (10) system preserves the package row convention Pi*theta = Gamma.

    Unit convention:
        - Temperatures are Celsius; loads are W; no energy integration is performed.

    Applicability:
        - Use as the v0.12 runner-level entry point for transparent setpoint-load calculation.

    Limitations:
        - Does not implement dynamic controller state, equipment sizing, plant/system response, nonlinear relinearization or BESTEST validation.

    Raises:
        ValueError: If inputs are invalid or the system cannot be solved.

    Examples:
        >>> s = [InternalSurfaceBalanceInput(1, 10.0, 2.0, 1.0, -20.0)]
        >>> a = AirBalanceInput(known_heat_flow_to_air_w=500.0, additional_air_temperature_coefficient_w_k=-50.0)
        >>> c = SensibleLoadControlInput('air_temperature', 20.0, 1.0, 0.0)
        >>> build_surface_air_system_with_load_control_c(s, a, c).load_control.limit_status
        'unconstrained'

    Tests:
        Unit tests:
            - tests/test_load_control.py::test_build_surface_air_system_with_load_control_returns_final_system
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    control = solve_sensible_load_for_setpoint_c(surface_inputs, air_balance_input, control_input)
    final_inputs = control.final_load_application
    surface_air_result = build_and_optionally_solve_surface_air_global_balance_c(
        final_inputs.augmented_surface_inputs,
        final_inputs.augmented_air_balance_input,
        True,
    )
    return SurfaceAirLoadControlBuildResult(
        load_control=control,
        surface_air_result=surface_air_result,
        notes=[
            "Final surface-air system was built with the load calculated by the v0.12 response-factor setpoint solver.",
            "This is a transparent calculation layer and not an equipment or application-standard controller model.",
        ],
    )


def sensible_load_application_result_to_dict(result: SensibleLoadApplicationResult) -> dict[str, Any]:
    """
    Summary:
        Convert a sensible-load application result to a JSON-serializable dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement with Formulae (3), (4) and (6) load terms
        Audit ID: CL-52017-026; EQ-52017-003; EQ-52017-004; EQ-52017-006
        Normative status: normative reporting support

    Mathematical form:
        SensibleLoadApplicationResult -> dict

    Parameters:
        result:
            Type: SensibleLoadApplicationResult
            Unit: dimensionless
            Meaning: Load application result to serialize.
            Valid range: Valid dataclass instance.
            Source: standard_core.load_control.apply_sensible_load_to_surface_air_inputs_c

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-serializable load application payload.

    Assumptions:
        - Nested dataclasses contain only JSON-compatible scalar fields after conversion.
        - Surface and air input objects are represented by explicit fields for audit readability.

    Sign convention:
        - Load signs are preserved exactly from the result object.

    Unit convention:
        - Loads are W and fluxes are W/m2.

    Applicability:
        - Use for reports, runner output and regression tests.

    Limitations:
        - This serialization does not validate physical plausibility.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> s = [InternalSurfaceBalanceInput(1, 10.0, 2.0)]
        >>> c = SensibleLoadControlInput('air_temperature', 20.0, 1.0, 0.0)
        >>> d = sensible_load_application_result_to_dict(apply_sensible_load_to_surface_air_inputs_c(s, AirBalanceInput(), c, 2.0))
        >>> d['sensible_load_w']
        2.0

    Tests:
        Unit tests:
            - tests/test_load_control.py::test_result_serialization_contains_load_and_solution
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return {
        "sensible_load_w": result.sensible_load_w,
        "convective_component_w": result.convective_component_w,
        "radiative_component_w": result.radiative_component_w,
        "radiative_heat_flux_w_m2": result.radiative_heat_flux_w_m2,
        "augmented_surface_inputs": [_surface_to_dict(item) for item in result.augmented_surface_inputs],
        "augmented_air_balance_input": _air_to_dict(result.augmented_air_balance_input),
        "notes": result.notes,
    }


def sensible_load_control_result_to_dict(result: SensibleLoadControlResult) -> dict[str, Any]:
    """
    Summary:
        Convert a sensible-load control result to a JSON-serializable dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement with Formulae (1), (2), (6) and (10)
        Audit ID: CL-52017-026; EQ-52017-001; EQ-52017-002; EQ-52017-006; EQ-52017-010
        Normative status: normative reporting support

    Mathematical form:
        SensibleLoadControlResult -> dict

    Parameters:
        result:
            Type: SensibleLoadControlResult
            Unit: dimensionless
            Meaning: Setpoint-solve result to serialize.
            Valid range: Valid dataclass instance.
            Source: standard_core.load_control.solve_sensible_load_for_setpoint_c

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-serializable setpoint-control payload.

    Assumptions:
        - Nested solution dictionaries were produced by the audited surface-air builder serialization.
        - Load limits and response factors are already explicit in the dataclass.

    Sign convention:
        - Positive and negative load signs are preserved.

    Unit convention:
        - Temperatures are Celsius and load is W.

    Applicability:
        - Use for runner outputs and final reports.

    Limitations:
        - Does not apply acceptance criteria to clipped-load temperature deviations.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> s = [InternalSurfaceBalanceInput(1, 10.0, 2.0, 1.0, -20.0)]
        >>> a = AirBalanceInput(known_heat_flow_to_air_w=500.0, additional_air_temperature_coefficient_w_k=-50.0)
        >>> c = SensibleLoadControlInput('air_temperature', 20.0, 1.0, 0.0)
        >>> sensible_load_control_result_to_dict(solve_sensible_load_for_setpoint_c(s, a, c))['limit_status']
        'unconstrained'

    Tests:
        Unit tests:
            - tests/test_load_control.py::test_result_serialization_contains_load_and_solution
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return {
        "control_input": {
            "target_type": result.control_input.target_type,
            "setpoint_temperature_c": result.control_input.setpoint_temperature_c,
            "convective_fraction": result.control_input.convective_fraction,
            "radiative_fraction": result.control_input.radiative_fraction,
            "operative_air_fraction": result.control_input.operative_air_fraction,
            "minimum_sensible_load_w": result.control_input.minimum_sensible_load_w,
            "maximum_sensible_load_w": result.control_input.maximum_sensible_load_w,
            "source_note": result.control_input.source_note,
        },
        "unconstrained_sensible_load_w": result.unconstrained_sensible_load_w,
        "applied_sensible_load_w": result.applied_sensible_load_w,
        "limit_status": result.limit_status,
        "base_target_temperature_c": result.base_target_temperature_c,
        "target_temperature_response_per_w_k_w": result.target_temperature_response_per_w_k_w,
        "final_target_temperature_c": result.final_target_temperature_c,
        "base_solution": result.base_solution,
        "unit_load_solution": result.unit_load_solution,
        "final_solution": result.final_solution,
        "final_load_application": sensible_load_application_result_to_dict(result.final_load_application),
        "notes": result.notes,
    }


def surface_air_load_control_build_result_to_dict(result: SurfaceAirLoadControlBuildResult) -> dict[str, Any]:
    """
    Summary:
        Convert a load-controlled surface-air build result to a JSON-serializable dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement with Formula (10) and load-control output
        Audit ID: CL-52017-026; EQ-52017-010
        Normative status: normative reporting support

    Mathematical form:
        SurfaceAirLoadControlBuildResult -> dict(load_control, surface_air_result, notes)

    Parameters:
        result:
            Type: SurfaceAirLoadControlBuildResult
            Unit: dimensionless
            Meaning: Load-controlled build result to serialize.
            Valid range: Valid dataclass instance.
            Source: standard_core.load_control.build_surface_air_system_with_load_control_c

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-serializable result with load-control details and final Formula (10) system.

    Assumptions:
        - The final surface-air result corresponds to the same applied load reported in load_control.
        - The nested surface-air serialization preserves residuals for audit checks.

    Sign convention:
        - Load and residual signs are preserved.

    Unit convention:
        - Temperature outputs are Celsius and load outputs are W.

    Applicability:
        - Use in v0.12 runner outputs and tests.

    Limitations:
        - This serialization is not a model-validation report.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> s = [InternalSurfaceBalanceInput(1, 10.0, 2.0, 1.0, -20.0)]
        >>> a = AirBalanceInput(known_heat_flow_to_air_w=500.0, additional_air_temperature_coefficient_w_k=-50.0)
        >>> c = SensibleLoadControlInput('air_temperature', 20.0, 1.0, 0.0)
        >>> payload = surface_air_load_control_build_result_to_dict(build_surface_air_system_with_load_control_c(s, a, c))
        >>> 'load_control' in payload
        True

    Tests:
        Unit tests:
            - tests/test_load_control.py::test_result_serialization_contains_load_and_solution
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return {
        "load_control": sensible_load_control_result_to_dict(result.load_control),
        "surface_air_result": surface_air_build_result_to_dict(result.surface_air_result),
        "notes": result.notes,
    }


def _target_temperature_from_solution_payload(solution_payload: dict[str, Any], surface_inputs: list[InternalSurfaceBalanceInput], control_input: SensibleLoadControlInput) -> float:
    temperatures_by_label = solution_payload["temperature_by_label"]
    air_temperature_c = temperatures_by_label["theta_int_a_c"]
    if control_input.target_type == "air_temperature":
        return float(air_temperature_c)
    surface_temperatures_c = [temperatures_by_label[f"theta_is_{item.surface_index}_c"] for item in sorted(surface_inputs, key=lambda row: row.surface_index)]
    surface_areas_m2 = [item.area_m2 for item in sorted(surface_inputs, key=lambda row: row.surface_index)]
    radiant_c = mean_radiant_temperature_c(surface_temperatures_c, surface_areas_m2)
    assert control_input.operative_air_fraction is not None
    return operative_temperature_c(control_input.operative_air_fraction, air_temperature_c, radiant_c)


def _apply_load_limits(load_w: float, control_input: SensibleLoadControlInput) -> tuple[float, str]:
    if control_input.minimum_sensible_load_w is not None and load_w < control_input.minimum_sensible_load_w:
        return control_input.minimum_sensible_load_w, "clipped_to_minimum"
    if control_input.maximum_sensible_load_w is not None and load_w > control_input.maximum_sensible_load_w:
        return control_input.maximum_sensible_load_w, "clipped_to_maximum"
    return load_w, "unconstrained"


def _validate_control_input(control_input: SensibleLoadControlInput) -> None:
    if control_input.target_type not in {"air_temperature", "operative_temperature"}:
        raise ValueError("target_type must be 'air_temperature' or 'operative_temperature'.")
    values = [control_input.setpoint_temperature_c, control_input.convective_fraction, control_input.radiative_fraction]
    if not all(isfinite(value) for value in values):
        raise ValueError("setpoint and load split fractions must be finite.")
    if control_input.convective_fraction < 0.0 or control_input.convective_fraction > 1.0:
        raise ValueError("convective_fraction must be between 0 and 1.")
    if control_input.radiative_fraction < 0.0 or control_input.radiative_fraction > 1.0:
        raise ValueError("radiative_fraction must be between 0 and 1.")
    if abs((control_input.convective_fraction + control_input.radiative_fraction) - 1.0) > 1.0e-9:
        raise ValueError("convective_fraction + radiative_fraction must equal 1.0.")
    if control_input.target_type == "operative_temperature":
        if control_input.operative_air_fraction is None or not isfinite(control_input.operative_air_fraction):
            raise ValueError("operative_air_fraction is required for operative_temperature control.")
        if control_input.operative_air_fraction < 0.0 or control_input.operative_air_fraction > 1.0:
            raise ValueError("operative_air_fraction must be between 0 and 1.")
    elif control_input.operative_air_fraction is not None:
        if not isfinite(control_input.operative_air_fraction) or control_input.operative_air_fraction < 0.0 or control_input.operative_air_fraction > 1.0:
            raise ValueError("operative_air_fraction must be None or between 0 and 1.")
    if control_input.minimum_sensible_load_w is not None and not isfinite(control_input.minimum_sensible_load_w):
        raise ValueError("minimum_sensible_load_w must be finite or None.")
    if control_input.maximum_sensible_load_w is not None and not isfinite(control_input.maximum_sensible_load_w):
        raise ValueError("maximum_sensible_load_w must be finite or None.")
    if control_input.minimum_sensible_load_w is not None and control_input.maximum_sensible_load_w is not None:
        if control_input.minimum_sensible_load_w > control_input.maximum_sensible_load_w:
            raise ValueError("minimum_sensible_load_w shall be <= maximum_sensible_load_w.")


def _validate_surfaces(surface_inputs: list[InternalSurfaceBalanceInput]) -> None:
    if not surface_inputs:
        raise ValueError("at least one internal surface input is required.")
    expected = list(range(1, len(surface_inputs) + 1))
    actual = sorted(item.surface_index for item in surface_inputs)
    if actual != expected:
        raise ValueError("surface_index values must be contiguous and one-based.")
    for item in surface_inputs:
        if item.area_m2 <= 0.0 or not isfinite(item.area_m2):
            raise ValueError("surface area_m2 values must be finite and positive.")
        if item.convective_coefficient_w_m2k < 0.0 or not isfinite(item.convective_coefficient_w_m2k):
            raise ValueError("convective coefficients must be finite and non-negative.")
        if not isfinite(item.additional_surface_temperature_coefficient_w_m2k) or not isfinite(item.known_heat_flux_to_surface_w_m2):
            raise ValueError("surface additional coefficients and known fluxes must be finite.")
    if sum(item.area_m2 for item in surface_inputs) <= 0.0:
        raise ValueError("total internal surface area must be positive.")


def _finite_air_balance(air_balance_input: AirBalanceInput) -> bool:
    return (
        isfinite(air_balance_input.known_heat_flow_to_air_w)
        and isfinite(air_balance_input.additional_air_temperature_coefficient_w_k)
        and isfinite(air_balance_input.air_capacity_heat_flow_w)
    )


def _surface_to_dict(surface: InternalSurfaceBalanceInput) -> dict[str, Any]:
    return {
        "surface_index": surface.surface_index,
        "area_m2": surface.area_m2,
        "convective_coefficient_w_m2k": surface.convective_coefficient_w_m2k,
        "additional_surface_temperature_coefficient_w_m2k": surface.additional_surface_temperature_coefficient_w_m2k,
        "known_heat_flux_to_surface_w_m2": surface.known_heat_flux_to_surface_w_m2,
        "source_note": surface.source_note,
    }


def _air_to_dict(air: AirBalanceInput) -> dict[str, Any]:
    return {
        "known_heat_flow_to_air_w": air.known_heat_flow_to_air_w,
        "additional_air_temperature_coefficient_w_k": air.additional_air_temperature_coefficient_w_k,
        "air_capacity_heat_flow_w": air.air_capacity_heat_flow_w,
        "source_note": air.source_note,
    }
