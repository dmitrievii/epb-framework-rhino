"""Surface-air coefficient builders for ISO 52017-1 Formula (10)."""

from __future__ import annotations

from dataclasses import dataclass
from math import isfinite
from typing import Any

from .global_balance import (
    GlobalThermalBalanceSolution,
    GlobalThermalBalanceSystem,
    LinearNodeEquation,
    LinearTemperatureCoefficient,
    assemble_global_thermal_balance_system,
    global_balance_system_to_dict,
    solve_assembled_global_thermal_balance_c,
)


@dataclass(frozen=True)
class InternalSurfaceBalanceInput:
    """
    Summary:
        Input data for one internal-surface balance row with explicit surface-air coupling.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.3 and 6.4.5.2.2
        Table/Equation: Formula (4) with Formula (13) contribution
        Audit ID: EQ-52017-004; EQ-52017-013; EQ-52017-010

    Fields:
        surface_index:
            Type: int
            Unit: count
            Meaning: One-based index of the internal surface row in the Formula (10) system.
            Required: yes
            Default: none
            Valid range: 1 <= surface_index <= number_of_internal_surfaces
        area_m2:
            Type: float
            Unit: m2
            Meaning: Internal surface area used by the corresponding air-balance row.
            Required: yes
            Default: none
            Valid range: > 0
        convective_coefficient_w_m2k:
            Type: float
            Unit: W/(m2 K)
            Meaning: Convective surface coefficient used for q_c = h_c(theta_s - theta_a).
            Required: yes
            Default: none
            Valid range: >= 0
        additional_surface_temperature_coefficient_w_m2k:
            Type: float
            Unit: W/(m2 K)
            Meaning: User/application supplied linear coefficient on the surface temperature for all other linearized surface-balance terms.
            Required: no
            Default: 0.0
            Valid range: finite real number
        known_heat_flux_to_surface_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Known heat-flux part of the surface residual, positive to the internal surface.
            Required: no
            Default: 0.0
            Valid range: finite real number
        source_note:
            Type: str
            Unit: dimensionless
            Meaning: Traceability note for the row, e.g. linearized conduction plus short-wave known flux.
            Required: no
            Default: empty string
            Valid range: String

    Validation:
        - Numeric fields shall be finite.
        - area_m2 shall be positive and convective_coefficient_w_m2k shall be non-negative.

    Used by:
        - standard_core.coefficient_builder.build_internal_surface_balance_row_c
        - standard_core.coefficient_builder.build_surface_air_global_balance_system_c
    """

    surface_index: int
    area_m2: float
    convective_coefficient_w_m2k: float
    additional_surface_temperature_coefficient_w_m2k: float = 0.0
    known_heat_flux_to_surface_w_m2: float = 0.0
    source_note: str = ""


@dataclass(frozen=True)
class AirBalanceInput:
    """
    Summary:
        Input data for the internal-air balance row generated from explicit surface-air coupling terms.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2 and 6.4.5.2.2
        Table/Equation: Formula (3) with Formula (13) contributions
        Audit ID: EQ-52017-003; EQ-52017-013; EQ-52017-010

    Fields:
        known_heat_flow_to_air_w:
            Type: float
            Unit: W
            Meaning: Sum of known non-surface heat-flow terms in the air residual, positive to the internal air.
            Required: no
            Default: 0.0
            Valid range: finite real number
        additional_air_temperature_coefficient_w_k:
            Type: float
            Unit: W/K
            Meaning: Linear coefficient on the internal-air temperature from air-side terms such as ventilation or thermal bridges.
            Required: no
            Default: 0.0
            Valid range: finite real number
        air_capacity_heat_flow_w:
            Type: float
            Unit: W
            Meaning: Capacity term c_a*rho_int_a*V_int_a*dtheta_int_a/dt to subtract in Formula (3).
            Required: no
            Default: 0.0
            Valid range: finite real number
        source_note:
            Type: str
            Unit: dimensionless
            Meaning: Traceability note for known terms included in the air row.
            Required: no
            Default: empty string
            Valid range: String

    Validation:
        - Numeric fields shall be finite.
        - additional_air_temperature_coefficient_w_k shall be finite.
        - No automatic unit conversion is performed.

    Used by:
        - standard_core.coefficient_builder.build_internal_air_balance_row_c
        - standard_core.coefficient_builder.build_surface_air_global_balance_system_c
    """

    known_heat_flow_to_air_w: float = 0.0
    additional_air_temperature_coefficient_w_k: float = 0.0
    air_capacity_heat_flow_w: float = 0.0
    source_note: str = ""


@dataclass(frozen=True)
class SurfaceAirCoefficientBuildResult:
    """
    Summary:
        Result structure for a Formula (10) system built from explicit internal-surface and internal-air rows.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.4
        Table/Equation: Formula (10), assembled from Formulae (3), (4) and (13)
        Audit ID: EQ-52017-010; EQ-52017-003; EQ-52017-004; EQ-52017-013

    Fields:
        system:
            Type: GlobalThermalBalanceSystem
            Unit: dimensionless
            Meaning: Assembled coefficient matrix and known-term vector.
            Required: yes
            Default: none
            Valid range: Square system with number_of_internal_surfaces + 1 unknowns
        solution:
            Type: GlobalThermalBalanceSolution | None
            Unit: dimensionless
            Meaning: Optional solved temperature vector and residuals.
            Required: no
            Default: none
            Valid range: None or a successful solution object
        assembly_notes:
            Type: list[str]
            Unit: dimensionless
            Meaning: Short notes describing which physical terms were converted into matrix coefficients.
            Required: yes
            Default: none
            Valid range: List of strings

    Validation:
        - The contained system is validated by standard_core.global_balance.assemble_global_thermal_balance_system.
        - solution may be None when the caller requests assembly without solving.

    Used by:
        - standard_core.coefficient_builder.build_and_optionally_solve_surface_air_global_balance_c
        - standard_core.runner_support.run_case_file
    """

    system: GlobalThermalBalanceSystem
    solution: GlobalThermalBalanceSolution | None
    assembly_notes: list[str]


def build_internal_surface_balance_row_c(surface_input: InternalSurfaceBalanceInput, number_of_internal_surfaces: int) -> LinearNodeEquation:
    """
    Summary:
        Build one Formula (10) internal-surface row from explicit convective and known surface-balance terms.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.3, 6.4.4 and 6.4.5.2.2
        Annex: None
        Equation/Table: Formula (4), Formula (10) and Formula (13)
        Audit ID: EQ-52017-004; EQ-52017-010; EQ-52017-013
        Normative status: normative

    Mathematical form:
        (h_c + a_s) * theta_s_j - h_c * theta_int_a = -q_known

    Parameters:
        surface_input:
            Type: InternalSurfaceBalanceInput
            Unit: dimensionless
            Meaning: Surface row input with area, convective coefficient, additional linear surface coefficient, and known flux.
            Valid range: Validated dataclass instance.
            Source: user input, application standard, or separately audited coefficient builder
        number_of_internal_surfaces:
            Type: int
            Unit: count
            Meaning: Number N of internal surfaces delimiting the internal air.
            Valid range: >= 1.
            Source: building-zone geometry or application standard

    Returns:
        Type: LinearNodeEquation
        Unit: mixed row units, W/m2 residual basis
        Meaning: One sparse surface row ready for Formula (10) assembly.

    Assumptions:
        - The convective part uses q_c = h_c(theta_s - theta_a) from Formula (13).
        - All non-convective surface terms are already expressed as a linear surface coefficient plus a known flux.

    Sign convention:
        - known_heat_flux_to_surface_w_m2 is positive to the internal surface in the residual form.
        - The returned row is rearranged to Pi*theta = Gamma.

    Unit convention:
        - Surface rows are on a W/m2 residual basis.
        - No unit conversion is applied.

    Applicability:
        - Applicable when long-wave, conduction, solar and radiative-load terms have been externally linearized or provided as known terms for one time step.

    Limitations:
        - Does not calculate long-wave radiosity, transient conduction operators, solar distribution factors, or HVAC radiative split.

    Raises:
        ValueError: If indices, dimensions, area or coefficients are invalid.

    Examples:
        >>> s = InternalSurfaceBalanceInput(1, 10.0, 3.0, -1.0, 40.0)
        >>> row = build_internal_surface_balance_row_c(s, 1)
        >>> row.known_term
        -40.0

    Tests:
        Unit tests:
            - tests/test_coefficient_builder.py::test_build_internal_surface_balance_row_from_terms
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _validate_surface_input(surface_input, number_of_internal_surfaces)
    surface_unknown_index = surface_input.surface_index - 1
    air_unknown_index = number_of_internal_surfaces
    surface_coefficient = surface_input.convective_coefficient_w_m2k + surface_input.additional_surface_temperature_coefficient_w_m2k
    terms = [
        LinearTemperatureCoefficient(
            unknown_index=surface_unknown_index,
            coefficient=surface_coefficient,
            source_audit_id="EQ-52017-004;EQ-52017-013",
            description="internal surface residual coefficient on theta_s from convective plus user/application linearized terms",
        ),
        LinearTemperatureCoefficient(
            unknown_index=air_unknown_index,
            coefficient=-surface_input.convective_coefficient_w_m2k,
            source_audit_id="EQ-52017-013",
            description="internal surface residual coefficient on theta_int_a from convective coupling",
        ),
    ]
    return LinearNodeEquation(
        row_index=surface_unknown_index,
        node_label=f"theta_is_{surface_input.surface_index}_c",
        source_formula="Formula (4) with Formula (13)",
        terms=terms,
        known_term=-surface_input.known_heat_flux_to_surface_w_m2,
        notes=surface_input.source_note or "Surface row built from explicit convective and known/linearized surface terms.",
    )


def build_internal_air_balance_row_c(surface_inputs: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...], air_balance_input: AirBalanceInput, number_of_internal_surfaces: int | None = None) -> LinearNodeEquation:
    """
    Summary:
        Build the Formula (10) internal-air row from explicit area-weighted surface convection terms.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2, 6.4.4 and 6.4.5.2.2
        Annex: None
        Equation/Table: Formula (3), Formula (10) and Formula (13)
        Audit ID: EQ-52017-003; EQ-52017-010; EQ-52017-013
        Normative status: normative

    Mathematical form:
        sum(A_j*h_j*theta_s_j) + (a_air - sum(A_j*h_j))*theta_int_a = -(Phi_known - Phi_capacity)

    Parameters:
        surface_inputs:
            Type: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...]
            Unit: dimensionless
            Meaning: Surface definitions supplying A_j and h_j for the air balance.
            Valid range: Non-empty sequence with unique one-based surface indices.
            Source: user input, geometry model, or application standard
        air_balance_input:
            Type: AirBalanceInput
            Unit: dimensionless
            Meaning: Known non-surface air heat-flow terms, optional air-temperature coefficient, and optional air-capacity term.
            Valid range: Validated dataclass instance.
            Source: user input or separately audited heat-flow calculations
        number_of_internal_surfaces:
            Type: int | None
            Unit: count
            Meaning: Optional expected number N of internal surfaces; inferred from surface_inputs if omitted.
            Valid range: None or >= 1.
            Source: building-zone geometry or application standard

    Returns:
        Type: LinearNodeEquation
        Unit: mixed row units, W residual basis
        Meaning: Sparse internal-air row ready for Formula (10) assembly.

    Assumptions:
        - Each surface convective flux entering Formula (3) uses Formula (13) on the same h_c and area A_j.
        - The known_heat_flow_to_air_w input includes known parts of ventilation, convective gains, load terms, solar-to-air flow, air-layer flow and thermal bridges where applicable.
        - The additional_air_temperature_coefficient_w_k input includes linear air-temperature terms from ventilation, thermal bridges or other audited air-side builders.

    Sign convention:
        - known_heat_flow_to_air_w is positive to the internal air.
        - air_capacity_heat_flow_w is subtracted according to Formula (3).

    Unit convention:
        - The air row is on a W residual basis.
        - No conversion between W/m2 and W is performed except explicit multiplication by area_m2.

    Applicability:
        - Applicable to one time-step coefficient assembly for the internal-air node.

    Limitations:
        - Does not compute ventilation, gains, solar-to-air, thermal bridge or capacity terms; it only places supplied values into the row. Use standard_core.air_balance_terms for derived v0.12 air terms.

    Raises:
        ValueError: If indices, dimensions, area, coefficients or known terms are invalid.

    Examples:
        >>> s = InternalSurfaceBalanceInput(1, 10.0, 3.0)
        >>> row = build_internal_air_balance_row_c([s], AirBalanceInput(known_heat_flow_to_air_w=30.0))
        >>> row.known_term
        -30.0

    Tests:
        Unit tests:
            - tests/test_coefficient_builder.py::test_build_internal_air_balance_row_from_area_weighted_terms
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    surfaces = list(surface_inputs)
    inferred_n = number_of_internal_surfaces if number_of_internal_surfaces is not None else len(surfaces)
    _validate_surface_sequence(surfaces, inferred_n)
    _validate_air_input(air_balance_input)
    air_unknown_index = inferred_n
    terms: list[LinearTemperatureCoefficient] = []
    total_area_weighted_h_w_k = 0.0
    for surface in sorted(surfaces, key=lambda item: item.surface_index):
        area_weighted_h_w_k = surface.area_m2 * surface.convective_coefficient_w_m2k
        total_area_weighted_h_w_k += area_weighted_h_w_k
        terms.append(
            LinearTemperatureCoefficient(
                unknown_index=surface.surface_index - 1,
                coefficient=area_weighted_h_w_k,
                source_audit_id="EQ-52017-003;EQ-52017-013",
                description="area-weighted surface convection coefficient on theta_s in internal-air balance",
            )
        )
    terms.append(
        LinearTemperatureCoefficient(
            unknown_index=air_unknown_index,
            coefficient=-total_area_weighted_h_w_k + air_balance_input.additional_air_temperature_coefficient_w_k,
            source_audit_id="EQ-52017-003;EQ-52017-013",
            description="sum of area-weighted surface convection coefficients plus additional air-side coefficient on theta_int_a in internal-air balance",
        )
    )
    known_residual_w = air_balance_input.known_heat_flow_to_air_w - air_balance_input.air_capacity_heat_flow_w
    return LinearNodeEquation(
        row_index=air_unknown_index,
        node_label="theta_int_a_c",
        source_formula="Formula (3) with Formula (13)",
        terms=terms,
        known_term=-known_residual_w,
        notes=air_balance_input.source_note or "Air row built from explicit area-weighted surface convection and supplied known air terms.",
    )


def build_surface_air_global_balance_system_c(surface_inputs: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...], air_balance_input: AirBalanceInput) -> GlobalThermalBalanceSystem:
    """
    Summary:
        Assemble a Formula (10) system from explicit internal-surface rows and one internal-air row.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2, 6.4.3.3, 6.4.4 and 6.4.5.2.2
        Annex: None
        Equation/Table: Formulae (3), (4), (10) and (13)
        Audit ID: EQ-52017-003; EQ-52017-004; EQ-52017-010; EQ-52017-013
        Normative status: normative

    Mathematical form:
        surface balance rows + air balance row -> Pi*theta = Gamma

    Parameters:
        surface_inputs:
            Type: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...]
            Unit: dimensionless
            Meaning: One input object per internal surface.
            Valid range: Non-empty sequence with contiguous one-based indices.
            Source: user input, geometry model, or application standard
        air_balance_input:
            Type: AirBalanceInput
            Unit: dimensionless
            Meaning: Known non-surface air terms and capacity term.
            Valid range: Validated dataclass instance.
            Source: user input or separately audited heat-flow calculations

    Returns:
        Type: GlobalThermalBalanceSystem
        Unit: dimensionless
        Meaning: Dense Formula (10) coefficient matrix and known-term vector.

    Assumptions:
        - Surface rows are generated on a heat-flux-density basis and the air row on a heat-flow basis, as in the source equations.
        - Coefficients supplied as additional_surface_temperature_coefficient_w_m2k are already linearized for the current time step.

    Sign convention:
        - The assembled matrix follows Pi*theta = Gamma.
        - Positive known heat flux to a surface or positive known heat flow to air moves to the right-hand side with a negative sign.

    Unit convention:
        - Surface row units and air row units remain row-specific.
        - No hidden conversion is performed beyond explicit area multiplication in the air row.

    Applicability:
        - Use for auditable early-stage Formula (10) assembly from surface/air terms before adding full physical operator builders.

    Limitations:
        - Does not derive terms from construction layers, view factors, radiosity solution, solar geometry, controls, ground coupling or multi-zone coupling.
        - v0.12 can derive selected air-side terms through standard_core.air_balance_terms before this function is called.

    Raises:
        ValueError: If surface or air inputs are invalid, or if assembled dimensions are inconsistent.

    Examples:
        >>> surfaces = [InternalSurfaceBalanceInput(1, 10.0, 2.0, 3.0, -100.0)]
        >>> system = build_surface_air_global_balance_system_c(surfaces, AirBalanceInput(-60.0))
        >>> system.unknown_labels
        ['theta_is_1_c', 'theta_int_a_c']

    Tests:
        Unit tests:
            - tests/test_coefficient_builder.py::test_build_surface_air_global_balance_system_and_solve
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    surfaces = list(surface_inputs)
    number_of_internal_surfaces = len(surfaces)
    _validate_surface_sequence(surfaces, number_of_internal_surfaces)
    rows = [build_internal_surface_balance_row_c(surface, number_of_internal_surfaces) for surface in sorted(surfaces, key=lambda item: item.surface_index)]
    rows.append(build_internal_air_balance_row_c(surfaces, air_balance_input, number_of_internal_surfaces))
    return assemble_global_thermal_balance_system(number_of_internal_surfaces, rows)


def build_and_optionally_solve_surface_air_global_balance_c(surface_inputs: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...], air_balance_input: AirBalanceInput, solve: bool = True) -> SurfaceAirCoefficientBuildResult:
    """
    Summary:
        Build and optionally solve a Formula (10) surface-air coefficient system for one time step.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2, 6.4.3.3, 6.4.4 and 6.4.5.2.2
        Annex: None
        Equation/Table: Formulae (3), (4), (10) and (13)
        Audit ID: EQ-52017-003; EQ-52017-004; EQ-52017-010; EQ-52017-013
        Normative status: normative

    Mathematical form:
        build Pi and Gamma from surface-air terms; if solve=True, compute theta = Pi^-1 Gamma

    Parameters:
        surface_inputs:
            Type: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...]
            Unit: dimensionless
            Meaning: One input object per internal surface.
            Valid range: Non-empty sequence with contiguous one-based indices.
            Source: user input, geometry model, or application standard
        air_balance_input:
            Type: AirBalanceInput
            Unit: dimensionless
            Meaning: Known non-surface air terms and capacity term.
            Valid range: Validated dataclass instance.
            Source: user input or separately audited heat-flow calculations
        solve:
            Type: bool
            Unit: dimensionless
            Meaning: Whether to solve the assembled system immediately.
            Valid range: True or False.
            Source: runner/user configuration

    Returns:
        Type: SurfaceAirCoefficientBuildResult
        Unit: dimensionless
        Meaning: Assembled system, optional solution, and traceability notes.

    Assumptions:
        - The supplied terms form a well-posed linear system if solve is True.
        - Solving is numerical plumbing, not a claim that a complete application-standard model has been implemented.

    Sign convention:
        - The returned system follows Pi*theta = Gamma.
        - The solved temperatures retain Celsius units.

    Unit convention:
        - No hidden unit conversion is applied.
        - Surface row and air row units remain row-specific.

    Applicability:
        - Use for v0.6 coefficient-builder demonstrations and unit tests.

    Limitations:
        - Full physical coefficient derivation and BESTEST validation are outside this version.

    Raises:
        ValueError: If inputs are invalid or the requested solve encounters a singular system.

    Examples:
        >>> surfaces = [InternalSurfaceBalanceInput(1, 10.0, 2.0, 3.0, -100.0)]
        >>> result = build_and_optionally_solve_surface_air_global_balance_c(surfaces, AirBalanceInput(-60.0))
        >>> result.solution is not None
        True

    Tests:
        Unit tests:
            - tests/test_coefficient_builder.py::test_build_and_optionally_solve_surface_air_global_balance
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    system = build_surface_air_global_balance_system_c(surface_inputs, air_balance_input)
    solution = solve_assembled_global_thermal_balance_c(system) if solve else None
    assembly_notes = [
        "Internal-surface rows use Formula (4) residual structure plus Formula (13) convective coupling.",
        "Internal-air row uses Formula (3) residual structure plus area-weighted Formula (13) convective coupling.",
        "Non-convective coefficients are explicit user/application supplied terms, not hidden physical defaults.",
        "The air row can include an additional linear air-temperature coefficient for derived ventilation or thermal-bridge terms.",
    ]
    return SurfaceAirCoefficientBuildResult(system=system, solution=solution, assembly_notes=assembly_notes)


def surface_air_build_result_to_dict(result: SurfaceAirCoefficientBuildResult) -> dict[str, Any]:
    """
    Summary:
        Convert a surface-air coefficient-build result to a JSON-serializable dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement with Formula (10) assembly output
        Audit ID: CL-52017-026; EQ-52017-010
        Normative status: normative

    Mathematical form:
        SurfaceAirCoefficientBuildResult -> dict(system, solution, assembly_notes)

    Parameters:
        result:
            Type: SurfaceAirCoefficientBuildResult
            Unit: dimensionless
            Meaning: Result object from build_and_optionally_solve_surface_air_global_balance_c.
            Valid range: Valid result object.
            Source: coefficient-builder runner or tests

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-serializable representation of the assembled system and optional solution.

    Assumptions:
        - The result was produced by this package and contains JSON-compatible scalar values.

    Sign convention:
        - Preserves the sign convention already encoded in the assembled system.

    Unit convention:
        - Preserves Celsius temperature outputs and row-specific coefficient units.

    Applicability:
        - Use in runners and reports for v0.6 surface-air coefficient-builder cases.

    Limitations:
        - Does not add derived physical metadata beyond the build result.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> r = build_and_optionally_solve_surface_air_global_balance_c([InternalSurfaceBalanceInput(1, 10.0, 2.0, 3.0, -100.0)], AirBalanceInput(-60.0))
        >>> 'system' in surface_air_build_result_to_dict(r)
        True

    Tests:
        Unit tests:
            - tests/test_coefficient_builder.py::test_surface_air_build_result_to_dict
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    solution = None
    if result.solution is not None:
        solution = {
            "unknown_labels": result.solution.unknown_labels,
            "temperatures_c": result.solution.temperatures_c,
            "temperature_by_label": result.solution.temperature_by_label,
            "residuals": result.solution.residuals,
            "max_abs_residual": max(abs(value) for value in result.solution.residuals),
        }
    return {
        "system": global_balance_system_to_dict(result.system),
        "solution": solution,
        "assembly_notes": list(result.assembly_notes),
    }


def _validate_surface_input(surface_input: InternalSurfaceBalanceInput, number_of_internal_surfaces: int) -> None:
    if number_of_internal_surfaces < 1:
        raise ValueError("number_of_internal_surfaces must be >= 1.")
    if surface_input.surface_index < 1 or surface_input.surface_index > number_of_internal_surfaces:
        raise ValueError("surface_index must be within 1..number_of_internal_surfaces.")
    if not _finite(surface_input.area_m2) or surface_input.area_m2 <= 0.0:
        raise ValueError("area_m2 must be a finite positive value.")
    if not _finite(surface_input.convective_coefficient_w_m2k) or surface_input.convective_coefficient_w_m2k < 0.0:
        raise ValueError("convective_coefficient_w_m2k must be finite and non-negative.")
    if not _finite(surface_input.additional_surface_temperature_coefficient_w_m2k):
        raise ValueError("additional_surface_temperature_coefficient_w_m2k must be finite.")
    if not _finite(surface_input.known_heat_flux_to_surface_w_m2):
        raise ValueError("known_heat_flux_to_surface_w_m2 must be finite.")


def _validate_surface_sequence(surface_inputs: list[InternalSurfaceBalanceInput], number_of_internal_surfaces: int) -> None:
    if number_of_internal_surfaces < 1:
        raise ValueError("at least one internal surface is required.")
    if len(surface_inputs) != number_of_internal_surfaces:
        raise ValueError("surface_inputs must contain exactly number_of_internal_surfaces entries.")
    expected = list(range(1, number_of_internal_surfaces + 1))
    actual = sorted(surface.surface_index for surface in surface_inputs)
    if actual != expected:
        raise ValueError("surface_index values must be contiguous one-based indices.")
    for surface in surface_inputs:
        _validate_surface_input(surface, number_of_internal_surfaces)


def _validate_air_input(air_balance_input: AirBalanceInput) -> None:
    if not _finite(air_balance_input.known_heat_flow_to_air_w):
        raise ValueError("known_heat_flow_to_air_w must be finite.")
    if not _finite(air_balance_input.additional_air_temperature_coefficient_w_k):
        raise ValueError("additional_air_temperature_coefficient_w_k must be finite.")
    if not _finite(air_balance_input.air_capacity_heat_flow_w):
        raise ValueError("air_capacity_heat_flow_w must be finite.")


def _finite(value: float) -> bool:
    return isinstance(value, (int, float)) and isfinite(float(value))
