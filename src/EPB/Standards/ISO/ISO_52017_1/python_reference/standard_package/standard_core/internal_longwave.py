"""Internal long-wave radiosity builders for ISO 52017-1 Formulae (29)-(30)."""

from __future__ import annotations

from dataclasses import dataclass
from math import isfinite
from typing import Any

from .coefficient_builder import AirBalanceInput, InternalSurfaceBalanceInput, SurfaceAirCoefficientBuildResult, build_internal_air_balance_row_c, surface_air_build_result_to_dict
from .global_balance import GlobalThermalBalanceSolution, GlobalThermalBalanceSystem, LinearNodeEquation, LinearTemperatureCoefficient, assemble_global_thermal_balance_system, solve_assembled_global_thermal_balance_c
from .radiation import STEFAN_BOLTZMANN_W_M2K4, internal_longwave_flux_w_m2, solve_internal_radiosities_w_m2


@dataclass(frozen=True)
class InternalLongwaveRadiosityInput:
    """
    Summary:
        Input data structure for one internal long-wave radiosity linearization step.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.5.2
        Table/Equation: Formula (29) and Formula (30)
        Audit ID: EQ-52017-029; EQ-52017-030

    Fields:
        view_factor_matrix:
            Type: list[list[float]]
            Unit: dimensionless
            Meaning: Internal-surface view-factor matrix F_jk used by the radiosity equations.
            Required: yes
            Default: none
            Valid range: Square matrix with non-negative entries.
        surface_reflectances:
            Type: list[float]
            Unit: dimensionless
            Meaning: Long-wave reflectance rho_j for each internal surface.
            Required: yes
            Default: none
            Valid range: 0 <= value <= 1.
        surface_emissivities:
            Type: list[float]
            Unit: dimensionless
            Meaning: Long-wave emissivity epsilon_j for each internal surface.
            Required: yes
            Default: none
            Valid range: 0 <= value <= 1.
        reference_surface_temperatures_c:
            Type: list[float]
            Unit: degC
            Meaning: Reference surface temperatures used to linearize Formulae (29)-(30) for the current time step.
            Required: yes
            Default: none
            Valid range: Thermodynamic temperature above 0 K after adding 273.15.
        stefan_boltzmann_w_m2k4:
            Type: float
            Unit: W/(m2 K4)
            Meaning: Stefan-Boltzmann constant used in the radiosity equation.
            Required: no
            Default: 5.670e-8
            Valid range: > 0.
        source_note:
            Type: str
            Unit: dimensionless
            Meaning: Traceability note for the view-factor and surface-property source.
            Required: no
            Default: empty string
            Valid range: String.

    Validation:
        - Matrix dimensions shall match the number of reference surface temperatures.
        - Reflectance and emissivity arrays shall match the number of surfaces.
        - All factors shall be finite and within their stated ranges.

    Used by:
        - standard_core.internal_longwave.linearize_internal_longwave_radiosity_terms_c
        - standard_core.internal_longwave.build_surface_air_system_with_internal_longwave_radiosity_c
    """

    view_factor_matrix: list[list[float]]
    surface_reflectances: list[float]
    surface_emissivities: list[float]
    reference_surface_temperatures_c: list[float]
    stefan_boltzmann_w_m2k4: float = STEFAN_BOLTZMANN_W_M2K4
    source_note: str = ""


@dataclass(frozen=True)
class InternalLongwaveLinearizationResult:
    """
    Summary:
        Result data structure for linearized internal long-wave surface-exchange terms.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.4 and 6.4.5.5.2
        Table/Equation: Formula (10), Formula (29) and Formula (30)
        Audit ID: EQ-52017-010; EQ-52017-029; EQ-52017-030

    Fields:
        reference_surface_temperatures_c:
            Type: list[float]
            Unit: degC
            Meaning: Reference surface temperatures used for the tangent linearization.
            Required: yes
            Default: none
            Valid range: finite values above absolute zero.
        reference_radiosities_w_m2:
            Type: list[float]
            Unit: W/m2
            Meaning: Solved Formula (30) radiosities at the reference temperatures.
            Required: yes
            Default: none
            Valid range: finite real values.
        reference_longwave_fluxes_w_m2:
            Type: list[float]
            Unit: W/m2
            Meaning: Formula (29) net heat-flow densities at the reference temperatures.
            Required: yes
            Default: none
            Valid range: finite real values.
        coefficient_matrix_w_m2k:
            Type: list[list[float]]
            Unit: W/(m2 K)
            Meaning: Tangent coefficients d(q_lr,j)/d(theta_s,k) for insertion into surface rows.
            Required: yes
            Default: none
            Valid range: square finite matrix.
        known_flux_terms_w_m2:
            Type: list[float]
            Unit: W/m2
            Meaning: Constant terms b_j in q_lr,j ≈ sum_k L_jk * theta_s,k + b_j.
            Required: yes
            Default: none
            Valid range: finite real values.
        notes:
            Type: list[str]
            Unit: dimensionless
            Meaning: Short audit notes describing the linearization and its limitations.
            Required: yes
            Default: none
            Valid range: List of strings.

    Validation:
        - Matrix and vector dimensions shall match the number of internal surfaces.
        - The tangent representation shall reproduce the reference long-wave flux at the reference temperatures.

    Used by:
        - standard_core.internal_longwave.internal_longwave_linearization_to_dict
        - standard_core.internal_longwave.build_surface_air_system_with_internal_longwave_radiosity_c
    """

    reference_surface_temperatures_c: list[float]
    reference_radiosities_w_m2: list[float]
    reference_longwave_fluxes_w_m2: list[float]
    coefficient_matrix_w_m2k: list[list[float]]
    known_flux_terms_w_m2: list[float]
    notes: list[str]


@dataclass(frozen=True)
class SurfaceAirInternalLongwaveBuildResult:
    """
    Summary:
        Result structure for a Formula (10) surface-air system including linearized internal long-wave radiosity terms.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.3, 6.4.4 and 6.4.5.5.2
        Table/Equation: Formula (4), Formula (10), Formula (29) and Formula (30)
        Audit ID: EQ-52017-004; EQ-52017-010; EQ-52017-029; EQ-52017-030

    Fields:
        surface_air_result:
            Type: SurfaceAirCoefficientBuildResult
            Unit: dimensionless
            Meaning: Assembled and optionally solved Formula (10) system.
            Required: yes
            Default: none
            Valid range: Valid build result.
        longwave_linearization:
            Type: InternalLongwaveLinearizationResult
            Unit: dimensionless
            Meaning: Linearized radiosity coefficients and known terms used in surface rows.
            Required: yes
            Default: none
            Valid range: Valid internal-longwave linearization result.
        notes:
            Type: list[str]
            Unit: dimensionless
            Meaning: Audit notes for the coupled build.
            Required: yes
            Default: none
            Valid range: List of strings.

    Validation:
        - The number of surface inputs shall match the number of radiosity surfaces.
        - The assembled Formula (10) system shall be square and dimensionally consistent.

    Used by:
        - standard_core.internal_longwave.surface_air_internal_longwave_build_result_to_dict
        - standard_core.runner_support.run_case_file
    """

    surface_air_result: SurfaceAirCoefficientBuildResult
    longwave_linearization: InternalLongwaveLinearizationResult
    notes: list[str]


def linearize_internal_longwave_radiosity_terms_c(longwave_input: InternalLongwaveRadiosityInput) -> InternalLongwaveLinearizationResult:
    """
    Summary:
        Linearize internal long-wave radiosity exchange into Formula (10) surface-row coefficients.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.4 and 6.4.5.5.2
        Annex: None
        Equation/Table: Formula (10), Formula (29) and Formula (30)
        Audit ID: EQ-52017-010; EQ-52017-029; EQ-52017-030
        Normative status: normative equation with package numerical linearization choice

    Mathematical form:
        q_lr(theta) ≈ q_lr(theta_ref) + J_q(theta_ref) * (theta - theta_ref)

    Parameters:
        longwave_input:
            Type: InternalLongwaveRadiosityInput
            Unit: dimensionless
            Meaning: View factors, long-wave surface properties and reference temperatures.
            Valid range: Validated dataclass instance.
            Source: enclosure geometry model, surface properties and current time-step reference state

    Returns:
        Type: InternalLongwaveLinearizationResult
        Unit: dimensionless
        Meaning: Reference radiosities, reference long-wave fluxes, tangent coefficients and known flux terms.

    Assumptions:
        - Internal surfaces are grey bodies, consistent with Formula (30).
        - The tangent linearization is performed around explicitly supplied reference surface temperatures.
        - View factors are supplied by the caller and are not derived from geometry by this package.

    Sign convention:
        - Positive q_lr is net long-wave heat received by the internal surface.
        - Coefficients are inserted in the surface residual form q_lr + other terms = 0.

    Unit convention:
        - Surface temperatures are supplied in degC and internally converted to K for T^4 terms.
        - Celsius temperature differences are equivalent to Kelvin temperature differences for tangent coefficients.

    Applicability:
        - Applicable for one time-step linearized Formula (10) assembly where internal long-wave exchange is represented by a fixed tangent operator.

    Limitations:
        - This is a tangent-linear operator, not a nonlinear iterative radiosity solve over the full time step.
        - The package does not check geometric reciprocity beyond basic matrix validation.

    Raises:
        ValueError: If matrix dimensions, factors, temperatures or the radiosity linear system are invalid.

    Examples:
        >>> inp = InternalLongwaveRadiosityInput([[0.0, 1.0], [1.0, 0.0]], [0.0, 0.0], [1.0, 1.0], [20.0, 20.0])
        >>> result = linearize_internal_longwave_radiosity_terms_c(inp)
        >>> [round(v, 9) for v in result.reference_longwave_fluxes_w_m2]
        [0.0, 0.0]

    Tests:
        Unit tests:
            - tests/test_internal_longwave_radiosity_builder.py::test_linearized_black_surface_coefficients_match_t4_derivative
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _validate_longwave_input(longwave_input)
    temperatures_k = [theta_c + 273.15 for theta_c in longwave_input.reference_surface_temperatures_c]
    radiosities = solve_internal_radiosities_w_m2(
        longwave_input.view_factor_matrix,
        longwave_input.surface_reflectances,
        longwave_input.surface_emissivities,
        temperatures_k,
        longwave_input.stefan_boltzmann_w_m2k4,
    )
    reference_fluxes = [
        internal_longwave_flux_w_m2(longwave_input.view_factor_matrix[j], radiosities, radiosities[j])
        for j in range(len(temperatures_k))
    ]
    tangent = _calculate_longwave_flux_jacobian_w_m2k(longwave_input, temperatures_k)
    known_terms = []
    for j, flux in enumerate(reference_fluxes):
        coefficient_dot_reference = sum(tangent[j][k] * longwave_input.reference_surface_temperatures_c[k] for k in range(len(temperatures_k)))
        known_terms.append(flux - coefficient_dot_reference)
    notes = [
        "Formula (30) radiosities are solved at explicit reference surface temperatures.",
        "Formula (29) fluxes are tangent-linearized into full surface-to-surface coefficients for Formula (10).",
        "The linearization reproduces the reference long-wave flux exactly at the reference temperatures.",
    ]
    return InternalLongwaveLinearizationResult(
        reference_surface_temperatures_c=list(longwave_input.reference_surface_temperatures_c),
        reference_radiosities_w_m2=radiosities,
        reference_longwave_fluxes_w_m2=reference_fluxes,
        coefficient_matrix_w_m2k=tangent,
        known_flux_terms_w_m2=known_terms,
        notes=notes,
    )


def build_surface_air_system_with_internal_longwave_radiosity_c(surface_inputs: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...], longwave_input: InternalLongwaveRadiosityInput, air_balance_input: AirBalanceInput, solve: bool = True) -> SurfaceAirInternalLongwaveBuildResult:
    """
    Summary:
        Build and optionally solve a Formula (10) surface-air system with linearized internal long-wave radiosity coupling.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2, 6.4.3.3, 6.4.4 and 6.4.5.5.2
        Annex: None
        Equation/Table: Formula (3), Formula (4), Formula (10), Formula (13), Formula (29) and Formula (30)
        Audit ID: EQ-52017-003; EQ-52017-004; EQ-52017-010; EQ-52017-013; EQ-52017-029; EQ-52017-030
        Normative status: normative equation system with package tangent-linearization choice

    Mathematical form:
        surface rows: q_c + q_known + q_lr_linear = 0; air row: Formula (3); assembled as Pi*theta = Gamma

    Parameters:
        surface_inputs:
            Type: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...]
            Unit: dimensionless
            Meaning: Internal-surface row inputs containing area, convective coefficient and non-long-wave known/linearized terms.
            Valid range: Non-empty sequence with contiguous one-based surface indices.
            Source: user input, geometry model or other audited builders
        longwave_input:
            Type: InternalLongwaveRadiosityInput
            Unit: dimensionless
            Meaning: Internal long-wave view-factor and surface-property data for the same surfaces.
            Valid range: Same number of surfaces as surface_inputs.
            Source: geometry/radiation model and surface-property input
        air_balance_input:
            Type: AirBalanceInput
            Unit: dimensionless
            Meaning: Known non-surface terms and optional air-capacity term for Formula (3).
            Valid range: Validated dataclass instance.
            Source: user input or separately audited heat-flow calculations
        solve:
            Type: bool
            Unit: dimensionless
            Meaning: Whether to solve the assembled system immediately.
            Valid range: True or False.
            Source: runner/user configuration

    Returns:
        Type: SurfaceAirInternalLongwaveBuildResult
        Unit: dimensionless
        Meaning: Assembled system, optional solution and internal-longwave linearization metadata.

    Assumptions:
        - Long-wave exchange is represented by one tangent-linear operator around the supplied reference state.
        - Surface ordering in surface_inputs matches the ordering in the view-factor matrix.
        - Non-long-wave terms are supplied explicitly and are not silently defaulted.

    Sign convention:
        - Positive internal long-wave flux is heat received by a surface.
        - Positive known surface flux moves to the right-hand side with a negative sign in Pi*theta = Gamma.

    Unit convention:
        - Surface rows remain on a W/m2 basis and the air row remains on a W basis.
        - No hidden unit conversion is performed.

    Applicability:
        - Use for auditable Formula (10) assembly where internal long-wave coupling between surfaces shall be derived from Formulae (29)-(30).

    Limitations:
        - Does not iterate the nonlinear T^4 radiosity equations after solving the temperatures.
        - Does not calculate view factors from geometry, solar terms, HVAC controls, ISO 13370 ground coupling or multi-zone coupling.

    Raises:
        ValueError: If surface indices, dimensions, radiosity input or the requested solve are invalid.

    Examples:
        >>> s = [InternalSurfaceBalanceInput(1, 10.0, 3.0, -1.0, 20.0), InternalSurfaceBalanceInput(2, 10.0, 3.0, -1.0, 20.0)]
        >>> lw = InternalLongwaveRadiosityInput([[0.0, 1.0], [1.0, 0.0]], [0.0, 0.0], [1.0, 1.0], [20.0, 20.0])
        >>> result = build_surface_air_system_with_internal_longwave_radiosity_c(s, lw, AirBalanceInput())
        >>> [round(v, 6) for v in result.surface_air_result.solution.temperatures_c]
        [20.0, 20.0, 20.0]

    Tests:
        Unit tests:
            - tests/test_internal_longwave_radiosity_builder.py::test_surface_air_system_with_internal_longwave_solves_reference_state
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    surfaces = list(surface_inputs)
    _validate_surface_sequence_for_longwave(surfaces)
    if len(surfaces) != len(longwave_input.reference_surface_temperatures_c):
        raise ValueError("longwave_input shall contain the same number of surfaces as surface_inputs.")
    linearization = linearize_internal_longwave_radiosity_terms_c(longwave_input)
    rows = _build_surface_rows_with_internal_longwave(surfaces, linearization)
    rows.append(build_internal_air_balance_row_c(surfaces, air_balance_input, len(surfaces)))
    system = assemble_global_thermal_balance_system(len(surfaces), rows)
    solution = solve_assembled_global_thermal_balance_c(system) if solve else None
    surface_air_result = SurfaceAirCoefficientBuildResult(
        system=system,
        solution=solution,
        assembly_notes=[
            "Internal-surface rows include Formula (13) convection plus linearized Formulae (29)-(30) internal long-wave coupling.",
            "Internal-air row uses Formula (3) residual structure plus area-weighted Formula (13) convective coupling.",
            "The radiosity operator is tangent-linear at the explicitly supplied reference surface temperatures.",
        ],
    )
    notes = [
        "Internal long-wave exchange is no longer a manually supplied known surface flux in this builder.",
        "View factors and long-wave properties remain explicit inputs from geometry/surface-property preprocessing.",
    ]
    return SurfaceAirInternalLongwaveBuildResult(surface_air_result=surface_air_result, longwave_linearization=linearization, notes=notes)


def internal_longwave_linearization_to_dict(result: InternalLongwaveLinearizationResult) -> dict[str, Any]:
    """
    Summary:
        Convert an internal long-wave linearization result to a JSON-serializable dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1 and 6.4.5.5.2
        Annex: None
        Equation/Table: Calculation report requirement with Formula (29) and Formula (30) metadata
        Audit ID: CL-52017-026; EQ-52017-029; EQ-52017-030
        Normative status: normative reporting support

    Mathematical form:
        InternalLongwaveLinearizationResult -> dict(reference state, coefficients, known terms)

    Parameters:
        result:
            Type: InternalLongwaveLinearizationResult
            Unit: dimensionless
            Meaning: Linearization result produced by linearize_internal_longwave_radiosity_terms_c.
            Valid range: Valid result object.
            Source: internal-longwave builder

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-serializable representation of the internal long-wave tangent operator.

    Assumptions:
        - The result was produced by this package.
        - Matrix and vector dimensions are already valid.

    Sign convention:
        - Positive reference_longwave_fluxes_w_m2 means net heat received by the surface.

    Unit convention:
        - Coefficients are W/(m2 K); known terms and fluxes are W/m2.

    Applicability:
        - Use in runners and reports for v0.12 internal long-wave builder cases.

    Limitations:
        - Does not recompute or validate the linearization.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> inp = InternalLongwaveRadiosityInput([[0.0, 1.0], [1.0, 0.0]], [0.0, 0.0], [1.0, 1.0], [20.0, 20.0])
        >>> 'coefficient_matrix_w_m2k' in internal_longwave_linearization_to_dict(linearize_internal_longwave_radiosity_terms_c(inp))
        True

    Tests:
        Unit tests:
            - tests/test_internal_longwave_radiosity_builder.py::test_internal_longwave_serialization_contains_coefficients
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return {
        "reference_surface_temperatures_c": list(result.reference_surface_temperatures_c),
        "reference_radiosities_w_m2": list(result.reference_radiosities_w_m2),
        "reference_longwave_fluxes_w_m2": list(result.reference_longwave_fluxes_w_m2),
        "coefficient_matrix_w_m2k": [list(row) for row in result.coefficient_matrix_w_m2k],
        "known_flux_terms_w_m2": list(result.known_flux_terms_w_m2),
        "notes": list(result.notes),
    }


def surface_air_internal_longwave_build_result_to_dict(result: SurfaceAirInternalLongwaveBuildResult) -> dict[str, Any]:
    """
    Summary:
        Convert a surface-air internal-longwave build result to a JSON-serializable dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1, 6.4.4 and 6.4.5.5.2
        Annex: None
        Equation/Table: Calculation report requirement, Formula (10), Formula (29) and Formula (30)
        Audit ID: CL-52017-026; EQ-52017-010; EQ-52017-029; EQ-52017-030
        Normative status: normative reporting support

    Mathematical form:
        SurfaceAirInternalLongwaveBuildResult -> dict(surface_air_result, longwave_linearization, notes)

    Parameters:
        result:
            Type: SurfaceAirInternalLongwaveBuildResult
            Unit: dimensionless
            Meaning: Result from build_surface_air_system_with_internal_longwave_radiosity_c.
            Valid range: Valid result object.
            Source: internal-longwave builder or runner

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-serializable build-result payload for outputs and reports.

    Assumptions:
        - The nested surface-air result and linearization result were produced by this package.

    Sign convention:
        - Preserves the sign conventions encoded in the nested result objects.

    Unit convention:
        - Surface row, air row, flux and temperature units are preserved in the payload names.

    Applicability:
        - Use in run_case.py and tests for v0.12 internal-longwave builder cases.

    Limitations:
        - Does not add a nonlinear post-solve radiosity residual check.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> s = [InternalSurfaceBalanceInput(1, 10.0, 3.0, -1.0, 20.0), InternalSurfaceBalanceInput(2, 10.0, 3.0, -1.0, 20.0)]
        >>> lw = InternalLongwaveRadiosityInput([[0.0, 1.0], [1.0, 0.0]], [0.0, 0.0], [1.0, 1.0], [20.0, 20.0])
        >>> payload = surface_air_internal_longwave_build_result_to_dict(build_surface_air_system_with_internal_longwave_radiosity_c(s, lw, AirBalanceInput()))
        >>> 'longwave_linearization' in payload
        True

    Tests:
        Unit tests:
            - tests/test_internal_longwave_radiosity_builder.py::test_internal_longwave_serialization_contains_coefficients
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return {
        "surface_air_result": surface_air_build_result_to_dict(result.surface_air_result),
        "longwave_linearization": internal_longwave_linearization_to_dict(result.longwave_linearization),
        "notes": list(result.notes),
    }


def _build_surface_rows_with_internal_longwave(surface_inputs: list[InternalSurfaceBalanceInput], linearization: InternalLongwaveLinearizationResult) -> list[LinearNodeEquation]:
    n = len(surface_inputs)
    rows: list[LinearNodeEquation] = []
    for surface in sorted(surface_inputs, key=lambda item: item.surface_index):
        j = surface.surface_index - 1
        terms: list[LinearTemperatureCoefficient] = []
        for k, coefficient in enumerate(linearization.coefficient_matrix_w_m2k[j]):
            if coefficient != 0.0:
                terms.append(
                    LinearTemperatureCoefficient(
                        unknown_index=k,
                        coefficient=coefficient,
                        source_audit_id="EQ-52017-029;EQ-52017-030",
                        description="linearized internal long-wave radiosity coefficient on internal surface temperature",
                    )
                )
        own_coefficient = surface.convective_coefficient_w_m2k + surface.additional_surface_temperature_coefficient_w_m2k
        terms.append(
            LinearTemperatureCoefficient(
                unknown_index=j,
                coefficient=own_coefficient,
                source_audit_id="EQ-52017-004;EQ-52017-013",
                description="internal surface residual coefficient on theta_s from convection plus non-long-wave linearized terms",
            )
        )
        terms.append(
            LinearTemperatureCoefficient(
                unknown_index=n,
                coefficient=-surface.convective_coefficient_w_m2k,
                source_audit_id="EQ-52017-013",
                description="internal surface residual coefficient on theta_int_a from convective coupling",
            )
        )
        known_residual = surface.known_heat_flux_to_surface_w_m2 + linearization.known_flux_terms_w_m2[j]
        rows.append(
            LinearNodeEquation(
                row_index=j,
                node_label=f"theta_is_{surface.surface_index}_c",
                source_formula="Formula (4) with Formula (13), Formula (29) and Formula (30)",
                terms=terms,
                known_term=-known_residual,
                notes=surface.source_note or "Surface row built with explicit convection, supplied non-long-wave terms and linearized internal long-wave radiosity.",
            )
        )
    return rows


def _calculate_longwave_flux_jacobian_w_m2k(longwave_input: InternalLongwaveRadiosityInput, surface_temperatures_k: list[float]) -> list[list[float]]:
    n = len(surface_temperatures_k)
    matrix = _radiosity_matrix(longwave_input.view_factor_matrix, longwave_input.surface_reflectances)
    derivative_rhs_by_temperature = [
        4.0 * longwave_input.surface_emissivities[k] * longwave_input.stefan_boltzmann_w_m2k4 * surface_temperatures_k[k] ** 3
        for k in range(n)
    ]
    d_j_d_theta_columns: list[list[float]] = []
    for k in range(n):
        rhs = [0.0] * n
        rhs[k] = derivative_rhs_by_temperature[k]
        d_j_d_theta_columns.append(_solve_linear_system(matrix, rhs))
    tangent = [[0.0 for _ in range(n)] for _ in range(n)]
    for surface_j in range(n):
        for temperature_k in range(n):
            value = -d_j_d_theta_columns[temperature_k][surface_j]
            for receiver in range(n):
                value += longwave_input.view_factor_matrix[surface_j][receiver] * d_j_d_theta_columns[temperature_k][receiver]
            tangent[surface_j][temperature_k] = value
    return tangent


def _radiosity_matrix(view_factor_matrix: list[list[float]], reflectances: list[float]) -> list[list[float]]:
    n = len(reflectances)
    matrix: list[list[float]] = []
    for j in range(n):
        matrix.append([(1.0 if j == k else 0.0) - reflectances[j] * view_factor_matrix[j][k] for k in range(n)])
    return matrix


def _validate_longwave_input(longwave_input: InternalLongwaveRadiosityInput) -> None:
    n = len(longwave_input.reference_surface_temperatures_c)
    if n < 1:
        raise ValueError("at least one internal surface is required.")
    if len(longwave_input.view_factor_matrix) != n or any(len(row) != n for row in longwave_input.view_factor_matrix):
        raise ValueError("view_factor_matrix must be square and match the number of reference surface temperatures.")
    if len(longwave_input.surface_reflectances) != n or len(longwave_input.surface_emissivities) != n:
        raise ValueError("surface_reflectances and surface_emissivities shall match the number of surfaces.")
    if not _finite(longwave_input.stefan_boltzmann_w_m2k4) or longwave_input.stefan_boltzmann_w_m2k4 <= 0.0:
        raise ValueError("stefan_boltzmann_w_m2k4 must be finite and greater than zero.")
    for j in range(n):
        if not _finite(longwave_input.reference_surface_temperatures_c[j]) or longwave_input.reference_surface_temperatures_c[j] <= -273.15:
            raise ValueError("reference surface temperatures must be finite and above absolute zero.")
        _check_fraction("surface_reflectance", longwave_input.surface_reflectances[j])
        _check_fraction("surface_emissivity", longwave_input.surface_emissivities[j])
        for factor in longwave_input.view_factor_matrix[j]:
            if not _finite(factor) or factor < 0.0:
                raise ValueError("view factors must be finite and non-negative.")


def _validate_surface_sequence_for_longwave(surface_inputs: list[InternalSurfaceBalanceInput]) -> None:
    if not surface_inputs:
        raise ValueError("surface_inputs must contain at least one surface.")
    expected = list(range(1, len(surface_inputs) + 1))
    actual = sorted(surface.surface_index for surface in surface_inputs)
    if actual != expected:
        raise ValueError("surface_index values must be contiguous one-based indices.")
    for surface in surface_inputs:
        if not _finite(surface.area_m2) or surface.area_m2 <= 0.0:
            raise ValueError("area_m2 must be a finite positive value.")
        if not _finite(surface.convective_coefficient_w_m2k) or surface.convective_coefficient_w_m2k < 0.0:
            raise ValueError("convective_coefficient_w_m2k must be finite and non-negative.")
        if not _finite(surface.additional_surface_temperature_coefficient_w_m2k):
            raise ValueError("additional_surface_temperature_coefficient_w_m2k must be finite.")
        if not _finite(surface.known_heat_flux_to_surface_w_m2):
            raise ValueError("known_heat_flux_to_surface_w_m2 must be finite.")


def _check_fraction(name: str, value: float) -> None:
    if not _finite(value) or not 0.0 <= value <= 1.0:
        raise ValueError(f"{name} must be finite and between 0 and 1.")


def _finite(value: float) -> bool:
    return isinstance(value, (int, float)) and isfinite(float(value))


def _solve_linear_system(matrix: list[list[float]], rhs: list[float]) -> list[float]:
    n = len(rhs)
    a = [list(row) + [rhs_value] for row, rhs_value in zip(matrix, rhs)]
    for col in range(n):
        pivot = max(range(col, n), key=lambda row: abs(a[row][col]))
        if abs(a[pivot][col]) < 1e-14:
            raise ValueError("linear system is singular.")
        if pivot != col:
            a[col], a[pivot] = a[pivot], a[col]
        pivot_value = a[col][col]
        for j in range(col, n + 1):
            a[col][j] /= pivot_value
        for row in range(n):
            if row == col:
                continue
            factor = a[row][col]
            for j in range(col, n + 1):
                a[row][j] -= factor * a[col][j]
    return [a[row][n] for row in range(n)]
