"""External-surface boundary-term builders for ISO 52017-1 Formula (9)."""

from __future__ import annotations

from dataclasses import asdict, dataclass
from math import isfinite
from typing import Any

from .coefficient_builder import AirBalanceInput, InternalSurfaceBalanceInput, SurfaceAirCoefficientBuildResult, build_and_optionally_solve_surface_air_global_balance_c
from .radiation import external_longwave_coefficient_w_m2k, sky_longwave_correction_w_m2
from .solar import external_opaque_shortwave_flux_w_m2
from .systems import solve_global_thermal_system_c
from .transient_conduction import ConstructionLayer1D, TransientConductionSurfaceOperator, apply_conduction_operator_to_surface_input_c, transient_conduction_operator_to_dict


@dataclass(frozen=True)
class ExternalSurfaceBoundaryInput:
    """
    Summary:
        Input data structure for one linearized external-surface boundary balance.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.6, 6.4.5.2.2, 6.4.5.4.1 and 6.4.5.5.1
        Table/Equation: Formula (9), Formula (13), Formula (19), Formula (26), Formula (27) and Formula (28)
        Audit ID: EQ-52017-009; EQ-52017-013; EQ-52017-019; EQ-52017-026; EQ-52017-027; EQ-52017-028

    Fields:
        external_convective_coefficient_w_m2k:
            Type: float
            Unit: W/(m2 K)
            Meaning: External convective heat-transfer coefficient used in the external surface balance.
            Required: yes
            Default: none
            Valid range: >= 0
        external_air_temperature_c:
            Type: float
            Unit: degC
            Meaning: External air temperature for convection and long-wave exchange with the external environment.
            Required: yes
            Default: none
            Valid range: finite real number
        solar_absorptance:
            Type: float
            Unit: dimensionless
            Meaning: Solar absorptance of the opaque external surface.
            Required: yes
            Default: none
            Valid range: 0 <= value <= 1
        sunlit_factor:
            Type: float
            Unit: dimensionless
            Meaning: Sunlit factor for direct radiation on the external surface.
            Required: yes
            Default: none
            Valid range: 0 <= value <= 1
        direct_irradiance_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Direct irradiance already projected to the external surface.
            Required: yes
            Default: none
            Valid range: >= 0
        diffuse_irradiance_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Diffuse irradiance already projected to the external surface.
            Required: yes
            Default: none
            Valid range: >= 0
        surface_emissivity:
            Type: float
            Unit: dimensionless
            Meaning: Long-wave emissivity of the external surface.
            Required: yes
            Default: none
            Valid range: 0 <= value <= 1
        longwave_reference_external_air_temperature_k:
            Type: float
            Unit: K
            Meaning: Fixed reference external-air temperature for Formula (27) coefficient calculation.
            Required: yes
            Default: none
            Valid range: > 0
        longwave_reference_external_surface_temperature_k:
            Type: float
            Unit: K
            Meaning: Fixed reference external-surface temperature for Formula (27) coefficient calculation.
            Required: yes
            Default: none
            Valid range: > 0
        sky_view_factor:
            Type: float
            Unit: dimensionless
            Meaning: View factor from the external surface to the sky.
            Required: yes
            Default: none
            Valid range: 0 <= value <= 1
        sky_temperature_k:
            Type: float
            Unit: K
            Meaning: Sky thermodynamic temperature for Formula (28).
            Required: yes
            Default: none
            Valid range: > 0
        source_note:
            Type: str
            Unit: dimensionless
            Meaning: Traceability note for this boundary-term set.
            Required: no
            Default: empty string
            Valid range: string

    Validation:
        - Heat-transfer coefficients shall be finite and non-negative.
        - Optical/radiative factors shall be in the interval [0, 1].
        - Thermodynamic temperatures shall be positive.
        - Irradiance values shall be non-negative.

    Used by:
        - standard_core.external_surface_boundary.build_external_surface_boundary_terms_c
        - standard_core.external_surface_boundary.build_backward_euler_1d_conduction_operator_with_external_boundary_c
    """

    external_convective_coefficient_w_m2k: float
    external_air_temperature_c: float
    solar_absorptance: float
    sunlit_factor: float
    direct_irradiance_w_m2: float
    diffuse_irradiance_w_m2: float
    surface_emissivity: float
    longwave_reference_external_air_temperature_k: float
    longwave_reference_external_surface_temperature_k: float
    sky_view_factor: float
    sky_temperature_k: float
    source_note: str = ""


@dataclass(frozen=True)
class ExternalSurfaceBoundaryTerms:
    """
    Summary:
        Output data structure for calculated external-surface boundary terms.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.6, 6.4.5.2.2, 6.4.5.4.1 and 6.4.5.5.1
        Table/Equation: Formula (9), Formula (13), Formula (19), Formula (26), Formula (27) and Formula (28)
        Audit ID: EQ-52017-009; EQ-52017-013; EQ-52017-019; EQ-52017-026; EQ-52017-027; EQ-52017-028

    Fields:
        external_convective_coefficient_w_m2k:
            Type: float
            Unit: W/(m2 K)
            Meaning: External convective coefficient retained in the linear boundary row.
            Required: yes
            Default: none
            Valid range: >= 0
        external_air_temperature_c:
            Type: float
            Unit: degC
            Meaning: External air temperature used by the boundary row.
            Required: yes
            Default: none
            Valid range: finite real number
        shortwave_heat_flux_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Absorbed external short-wave heat flux from Formula (19).
            Required: yes
            Default: none
            Valid range: >= 0
        longwave_coefficient_w_m2k:
            Type: float
            Unit: W/(m2 K)
            Meaning: Fixed external long-wave coefficient from Formula (27).
            Required: yes
            Default: none
            Valid range: >= 0
        sky_correction_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Sky correction term from Formula (28).
            Required: yes
            Default: none
            Valid range: finite real number
        known_received_heat_flux_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Known part of the external surface balance that is positive to the external surface.
            Required: yes
            Default: none
            Valid range: finite real number
        total_environment_coefficient_w_m2k:
            Type: float
            Unit: W/(m2 K)
            Meaning: Sum of external convective and fixed long-wave coefficients.
            Required: yes
            Default: none
            Valid range: >= 0
        notes:
            Type: str
            Unit: dimensionless
            Meaning: Traceability note for the generated boundary terms.
            Required: yes
            Default: none
            Valid range: non-empty string

    Validation:
        - Calculated terms shall remain finite.
        - Known received heat flux is calculated as (h_c + h_lr) * theta_e_a + q_sol - q_sk.

    Used by:
        - standard_core.external_surface_boundary.build_external_surface_boundary_terms_c
        - standard_core.external_surface_boundary.external_surface_boundary_terms_to_dict
    """

    external_convective_coefficient_w_m2k: float
    external_air_temperature_c: float
    shortwave_heat_flux_w_m2: float
    longwave_coefficient_w_m2k: float
    sky_correction_w_m2: float
    known_received_heat_flux_w_m2: float
    total_environment_coefficient_w_m2k: float
    notes: str


@dataclass(frozen=True)
class TransientConductionWithExternalBoundaryInput:
    """
    Summary:
        Input data structure for a one-dimensional conduction operator with an explicit external-surface boundary balance.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.6, 6.4.4, 6.4.5.1, 6.4.5.2.2, 6.4.5.4.1 and 6.4.5.5.1
        Table/Equation: Formula (9), Formula (10), Formula (11), Formula (12), Formula (13), Formula (19), Formula (26), Formula (27) and Formula (28)
        Audit ID: EQ-52017-009; EQ-52017-010; EQ-52017-011; EQ-52017-012; EQ-52017-013; EQ-52017-019; EQ-52017-026; EQ-52017-027; EQ-52017-028

    Fields:
        layers:
            Type: list[ConstructionLayer1D]
            Unit: dimensionless
            Meaning: Ordered construction layers from internal surface to external surface.
            Required: yes
            Default: none
            Valid range: non-empty list
        time_interval_s:
            Type: float
            Unit: s
            Meaning: Backward-Euler time-step length.
            Required: yes
            Default: none
            Valid range: > 0 and <= 3600
        previous_node_temperatures_c:
            Type: list[float]
            Unit: degC
            Meaning: Previous temperatures for the expanded finite-volume cells, ordered inside to outside.
            Required: yes
            Default: none
            Valid range: finite values with one value per cell
        external_boundary:
            Type: ExternalSurfaceBoundaryInput
            Unit: dimensionless
            Meaning: External surface convection, short-wave and long-wave boundary terms.
            Required: yes
            Default: none
            Valid range: valid ExternalSurfaceBoundaryInput
        source_note:
            Type: str
            Unit: dimensionless
            Meaning: Traceability note for this operator input.
            Required: no
            Default: empty string
            Valid range: string

    Validation:
        - Layer and previous-temperature counts shall be consistent.
        - No prescribed outer-boundary temperature is used; the external surface temperature is solved from Formula (9) terms.
        - Time interval shall be hourly or subhourly.

    Used by:
        - standard_core.external_surface_boundary.build_backward_euler_1d_conduction_operator_with_external_boundary_c
        - standard_core.external_surface_boundary.build_surface_air_system_with_external_surface_boundaries_c
    """

    layers: list[ConstructionLayer1D]
    time_interval_s: float
    previous_node_temperatures_c: list[float]
    external_boundary: ExternalSurfaceBoundaryInput
    source_note: str = ""


@dataclass(frozen=True)
class TransientConductionExternalBoundaryOperator:
    """
    Summary:
        Output data structure for a condensed internal-surface conduction operator with explicit external boundary terms.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.6, 6.4.4 and 6.4.5
        Table/Equation: Formula (9), Formula (10), Formula (11), Formula (12), Formula (13), Formula (19), Formula (26), Formula (27) and Formula (28)
        Audit ID: EQ-52017-009; EQ-52017-010; EQ-52017-011; EQ-52017-012; EQ-52017-013; EQ-52017-019; EQ-52017-026; EQ-52017-027; EQ-52017-028

    Fields:
        internal_surface_operator:
            Type: TransientConductionSurfaceOperator
            Unit: dimensionless
            Meaning: Condensed q_cd operator for the internal surface.
            Required: yes
            Default: none
            Valid range: valid TransientConductionSurfaceOperator
        external_boundary_terms:
            Type: ExternalSurfaceBoundaryTerms
            Unit: dimensionless
            Meaning: Calculated external convective, solar and long-wave terms used by the operator.
            Required: yes
            Default: none
            Valid range: valid ExternalSurfaceBoundaryTerms
        external_surface_temperature_response_to_internal_surface:
            Type: float
            Unit: dimensionless
            Meaning: Response coefficient a_e in theta_se = a_e * theta_si + b_e.
            Required: yes
            Default: none
            Valid range: finite real number
        external_surface_temperature_known_part_c:
            Type: float
            Unit: degC
            Meaning: Known part b_e in theta_se = a_e * theta_si + b_e.
            Required: yes
            Default: none
            Valid range: finite real number
        cell_thicknesses_m:
            Type: list[float]
            Unit: m
            Meaning: Finite-volume cell thicknesses used in the operator.
            Required: yes
            Default: none
            Valid range: positive values
        interface_conductances_w_m2k:
            Type: list[float]
            Unit: W/(m2 K)
            Meaning: Conductances from internal boundary through cell interfaces to external surface.
            Required: yes
            Default: none
            Valid range: positive values
        storage_coefficients_w_m2k:
            Type: list[float]
            Unit: W/(m2 K)
            Meaning: Backward-Euler storage coefficients for construction cells.
            Required: yes
            Default: none
            Valid range: positive values
        source_heat_fluxes_w_m2:
            Type: list[float]
            Unit: W/m2
            Meaning: Per-area volumetric source terms included in cell balances.
            Required: yes
            Default: none
            Valid range: finite values
        notes:
            Type: str
            Unit: dimensionless
            Meaning: Traceability and limitation note for the operator.
            Required: yes
            Default: none
            Valid range: non-empty string

    Validation:
        - The internal operator can be inserted into Formula (4) rows using the same sign convention as v0.7.
        - The external surface temperature is solved, not prescribed.

    Used by:
        - standard_core.external_surface_boundary.apply_external_boundary_operator_to_surface_input_c
        - standard_core.external_surface_boundary.external_boundary_operator_to_dict
    """

    internal_surface_operator: TransientConductionSurfaceOperator
    external_boundary_terms: ExternalSurfaceBoundaryTerms
    external_surface_temperature_response_to_internal_surface: float
    external_surface_temperature_known_part_c: float
    cell_thicknesses_m: list[float]
    interface_conductances_w_m2k: list[float]
    storage_coefficients_w_m2k: list[float]
    source_heat_fluxes_w_m2: list[float]
    notes: str


@dataclass(frozen=True)
class SurfaceAirExternalBoundaryBuildResult:
    """
    Summary:
        Output data structure for a surface-air Formula (10) build with external-surface boundary operators applied.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2, 6.4.3.3, 6.4.3.6, 6.4.4 and 6.4.5
        Table/Equation: Formula (3), Formula (4), Formula (9), Formula (10), Formula (11), Formula (12), Formula (13), Formula (19), Formula (26), Formula (27) and Formula (28)
        Audit ID: EQ-52017-003; EQ-52017-004; EQ-52017-009; EQ-52017-010; EQ-52017-011; EQ-52017-012; EQ-52017-013; EQ-52017-019; EQ-52017-026; EQ-52017-027; EQ-52017-028

    Fields:
        external_boundary_operators:
            Type: dict[int, TransientConductionExternalBoundaryOperator]
            Unit: dimensionless
            Meaning: External-boundary conduction operators keyed by one-based internal surface index.
            Required: yes
            Default: none
            Valid range: keys shall match surface rows where external boundary terms are applied
        modified_surface_inputs:
            Type: list[InternalSurfaceBalanceInput]
            Unit: dimensionless
            Meaning: Surface-row inputs after adding the derived conduction operator.
            Required: yes
            Default: none
            Valid range: non-empty list
        surface_air_result:
            Type: SurfaceAirCoefficientBuildResult
            Unit: dimensionless
            Meaning: Downstream Formula (10) build and optional solution.
            Required: yes
            Default: none
            Valid range: valid SurfaceAirCoefficientBuildResult
        notes:
            Type: list[str]
            Unit: dimensionless
            Meaning: Traceability notes for the external-boundary augmentation.
            Required: yes
            Default: none
            Valid range: list of strings

    Validation:
        - All external boundary operator keys shall refer to existing internal-surface rows.
        - Downstream surface-air assembly shall pass the existing Formula (10) checks.

    Used by:
        - standard_core.external_surface_boundary.build_surface_air_system_with_external_surface_boundaries_c
        - standard_core.external_surface_boundary.surface_air_external_boundary_build_result_to_dict
    """

    external_boundary_operators: dict[int, TransientConductionExternalBoundaryOperator]
    modified_surface_inputs: list[InternalSurfaceBalanceInput]
    surface_air_result: SurfaceAirCoefficientBuildResult
    notes: list[str]


def build_external_surface_boundary_terms_c(boundary_input: ExternalSurfaceBoundaryInput) -> ExternalSurfaceBoundaryTerms:
    """
    Summary:
        Calculate linearized external-surface boundary terms from convection, short-wave absorption and long-wave sky exchange.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.6, 6.4.5.2.2, 6.4.5.4.1 and 6.4.5.5.1
        Annex: None
        Equation/Table: Formula (9), Formula (13), Formula (19), Formula (26), Formula (27) and Formula (28)
        Audit ID: EQ-52017-009; EQ-52017-013; EQ-52017-019; EQ-52017-026; EQ-52017-027; EQ-52017-028
        Normative status: normative equation basis with documented linear boundary-row convention

    Mathematical form:
        q_known = (h_c + h_lr) * theta_e_a + q_sol - q_sk; h_env = h_c + h_lr

    Parameters:
        boundary_input:
            Type: ExternalSurfaceBoundaryInput
            Unit: dimensionless
            Meaning: External convective, optical, long-wave and sky input values.
            Valid range: Validated dataclass instance.
            Source: user input, climate/solar preprocessing, or application standard

    Returns:
        Type: ExternalSurfaceBoundaryTerms
        Unit: mixed
        Meaning: Boundary terms for the external surface balance row.

    Assumptions:
        - Direct and diffuse irradiance are already converted to the target surface.
        - The long-wave coefficient is fixed from the supplied reference temperatures.
        - The external-surface row uses positive heat flow to the external surface for q_c, q_lr, q_sol and q_cd.

    Sign convention:
        - known_received_heat_flux_w_m2 is positive to the external surface.
        - Solar absorption increases the known received heat flux; sky correction reduces it.

    Unit convention:
        - Celsius temperature differences are used as Kelvin differences; thermodynamic temperatures for radiation inputs are Kelvin.
        - No unit conversion is performed except theta_e_a_C to theta_e_a_K for Formula (28).

    Applicability:
        - Use as a coefficient-builder layer for Formula (9) external surfaces in hourly/subhourly opaque-element calculations.

    Limitations:
        - Does not calculate sky temperature, solar projection, shading geometry or exterior convective coefficients.

    Raises:
        ValueError: If any coefficient, factor, irradiance or temperature is outside the supported range.

    Examples:
        >>> b = ExternalSurfaceBoundaryInput(10.0, 0.0, 0.5, 1.0, 200.0, 0.0, 0.0, 283.15, 283.15, 0.0, 283.15)
        >>> build_external_surface_boundary_terms_c(b).shortwave_heat_flux_w_m2
        100.0

    Tests:
        Unit tests:
            - tests/test_external_surface_boundary.py::test_external_boundary_terms_from_solar_and_longwave_inputs
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _validate_external_boundary_input(boundary_input)
    shortwave_w_m2 = external_opaque_shortwave_flux_w_m2(
        boundary_input.solar_absorptance,
        boundary_input.sunlit_factor,
        boundary_input.direct_irradiance_w_m2,
        boundary_input.diffuse_irradiance_w_m2,
    )
    longwave_coefficient_w_m2k = external_longwave_coefficient_w_m2k(
        boundary_input.surface_emissivity,
        boundary_input.longwave_reference_external_air_temperature_k,
        boundary_input.longwave_reference_external_surface_temperature_k,
    )
    external_air_temperature_k = boundary_input.external_air_temperature_c + 273.15
    sky_correction_w_m2 = sky_longwave_correction_w_m2(
        boundary_input.sky_view_factor,
        boundary_input.surface_emissivity,
        external_air_temperature_k,
        boundary_input.sky_temperature_k,
    )
    total_environment_coefficient_w_m2k = boundary_input.external_convective_coefficient_w_m2k + longwave_coefficient_w_m2k
    known_received_heat_flux_w_m2 = (
        total_environment_coefficient_w_m2k * boundary_input.external_air_temperature_c
        + shortwave_w_m2
        - sky_correction_w_m2
    )
    notes = boundary_input.source_note or (
        "External-surface boundary terms from Formulae (9), (13), (19), (26), (27) and (28); "
        "convection and long-wave terms are represented as a fixed linear environment coefficient."
    )
    return ExternalSurfaceBoundaryTerms(
        external_convective_coefficient_w_m2k=boundary_input.external_convective_coefficient_w_m2k,
        external_air_temperature_c=boundary_input.external_air_temperature_c,
        shortwave_heat_flux_w_m2=shortwave_w_m2,
        longwave_coefficient_w_m2k=longwave_coefficient_w_m2k,
        sky_correction_w_m2=sky_correction_w_m2,
        known_received_heat_flux_w_m2=known_received_heat_flux_w_m2,
        total_environment_coefficient_w_m2k=total_environment_coefficient_w_m2k,
        notes=notes,
    )


def build_backward_euler_1d_conduction_operator_with_external_boundary_c(operator_input: TransientConductionWithExternalBoundaryInput) -> TransientConductionExternalBoundaryOperator:
    """
    Summary:
        Build a condensed internal-surface conduction operator while solving the external surface from Formula (9) terms.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.6, 6.4.4, 6.4.5.1, 6.4.5.2.2, 6.4.5.4.1 and 6.4.5.5.1
        Annex: None
        Equation/Table: Formula (9), Formula (10), Formula (11), Formula (12), Formula (13), Formula (19), Formula (26), Formula (27) and Formula (28)
        Audit ID: EQ-52017-009; EQ-52017-010; EQ-52017-011; EQ-52017-012; EQ-52017-013; EQ-52017-019; EQ-52017-026; EQ-52017-027; EQ-52017-028
        Normative status: normative equation basis with documented backward-Euler finite-volume discretization

    Mathematical form:
        cells plus external surface solve A*x = b0 + b1*theta_si; q_cd,int = G0*(theta_cell1 - theta_si)

    Parameters:
        operator_input:
            Type: TransientConductionWithExternalBoundaryInput
            Unit: dimensionless
            Meaning: Construction, previous temperature and external boundary data.
            Valid range: Validated dataclass with at least one expanded finite-volume cell.
            Source: user input, geometry/construction preprocessing, or application standard

    Returns:
        Type: TransientConductionExternalBoundaryOperator
        Unit: mixed
        Meaning: Condensed internal-surface operator and diagnostic external-boundary information.

    Assumptions:
        - Heat conduction through the construction is one-dimensional.
        - Backward Euler is a package numerical choice; ISO 52017-1 does not prescribe this discretization.
        - External convection, short-wave absorption and long-wave sky exchange are linearized at the current time step.

    Sign convention:
        - The returned internal q_cd is positive when heat is received by the internal surface from the construction.
        - External surface balance terms are positive to the external surface.

    Unit convention:
        - Inputs use m, s, W/m2, W/(m2 K), degC, K, kg/m3 and J/(kg K).
        - No hidden unit conversion is performed.

    Applicability:
        - Applicable as a transparent external-boundary coefficient builder for Formula (4) and Formula (10) assembly.

    Limitations:
        - Does not model transparent elements, ventilated cavities, ground coupling, nonlinear radiosity iteration or sky-temperature estimation.

    Raises:
        ValueError: If layer data, time step, previous temperatures or external boundary terms are invalid.

    Examples:
        >>> layer = ConstructionLayer1D(0.1, 1.0, 1.0, 1.0)
        >>> b = ExternalSurfaceBoundaryInput(10.0, 0.0, 0.0, 1.0, 0.0, 0.0, 0.0, 283.15, 283.15, 0.0, 283.15)
        >>> op_in = TransientConductionWithExternalBoundaryInput([layer], 3600.0, [0.0], b)
        >>> op = build_backward_euler_1d_conduction_operator_with_external_boundary_c(op_in)
        >>> round(op.internal_surface_operator.surface_heat_flux_coefficient_w_m2k, 3)
        -5.0

    Tests:
        Unit tests:
            - tests/test_external_surface_boundary.py::test_external_boundary_operator_matches_steady_convective_wall
            - tests/test_external_surface_boundary.py::test_external_solar_absorption_increases_internal_surface_known_flux
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    cells = _expand_layers_to_cells(operator_input.layers)
    _validate_external_operator_input(operator_input, len(cells))
    boundary_terms = build_external_surface_boundary_terms_c(operator_input.external_boundary)
    matrix, rhs_known, rhs_surface_coeff, interface_g, storage, sources = _assemble_cell_system_with_external_surface(operator_input, cells, boundary_terms)
    response = solve_global_thermal_system_c(matrix, rhs_surface_coeff)
    known = solve_global_thermal_system_c(matrix, rhs_known)
    first_boundary_conductance_w_m2k = interface_g[0]
    surface_heat_flux_coefficient_w_m2k = first_boundary_conductance_w_m2k * (response[0] - 1.0)
    surface_known_heat_flux_w_m2 = first_boundary_conductance_w_m2k * known[0]
    internal_operator = TransientConductionSurfaceOperator(
        surface_heat_flux_coefficient_w_m2k=surface_heat_flux_coefficient_w_m2k,
        surface_known_heat_flux_w_m2=surface_known_heat_flux_w_m2,
        node_temperature_response_to_internal_surface=response[:-1],
        node_temperature_known_part_c=known[:-1],
        cell_thicknesses_m=[cell["thickness_m"] for cell in cells],
        interface_conductances_w_m2k=interface_g,
        storage_coefficients_w_m2k=storage,
        source_heat_fluxes_w_m2=sources,
        notes=operator_input.source_note or "Backward-Euler conduction operator with Formula (9) external-surface boundary terms.",
    )
    return TransientConductionExternalBoundaryOperator(
        internal_surface_operator=internal_operator,
        external_boundary_terms=boundary_terms,
        external_surface_temperature_response_to_internal_surface=response[-1],
        external_surface_temperature_known_part_c=known[-1],
        cell_thicknesses_m=[cell["thickness_m"] for cell in cells],
        interface_conductances_w_m2k=interface_g,
        storage_coefficients_w_m2k=storage,
        source_heat_fluxes_w_m2=sources,
        notes=operator_input.source_note or "External surface is solved from convection, short-wave radiation and long-wave sky exchange; no prescribed outer temperature is used.",
    )


def apply_external_boundary_operator_to_surface_input_c(surface_input: InternalSurfaceBalanceInput, external_boundary_operator: TransientConductionExternalBoundaryOperator) -> InternalSurfaceBalanceInput:
    """
    Summary:
        Add a conduction operator with explicit external boundary terms to one internal-surface balance input.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.3, 6.4.3.6, 6.4.4 and 6.4.5
        Annex: None
        Equation/Table: Formula (4), Formula (9), Formula (10), Formula (11), Formula (12), Formula (13), Formula (19), Formula (26), Formula (27) and Formula (28)
        Audit ID: EQ-52017-004; EQ-52017-009; EQ-52017-010; EQ-52017-011; EQ-52017-012; EQ-52017-013; EQ-52017-019; EQ-52017-026; EQ-52017-027; EQ-52017-028
        Normative status: normative equation basis with documented numerical discretization choice

    Mathematical form:
        q_cd,int = c_cond*theta_si + q_known; add c_cond and q_known to the Formula (4) row input

    Parameters:
        surface_input:
            Type: InternalSurfaceBalanceInput
            Unit: dimensionless
            Meaning: Existing internal-surface row input.
            Valid range: Validated by the downstream coefficient builder.
            Source: user input or preprocessing
        external_boundary_operator:
            Type: TransientConductionExternalBoundaryOperator
            Unit: dimensionless
            Meaning: Condensed external-boundary conduction operator for the same surface.
            Valid range: valid operator object.
            Source: build_backward_euler_1d_conduction_operator_with_external_boundary_c

    Returns:
        Type: InternalSurfaceBalanceInput
        Unit: dimensionless
        Meaning: Surface input with derived conduction coefficient and known flux added.

    Assumptions:
        - The operator and surface input refer to the same internal surface and time step.
        - Existing additional surface coefficients are preserved.

    Sign convention:
        - Positive known conduction flux is positive to the internal surface.
        - The downstream Formula (4) row uses the existing coefficient_builder residual convention.

    Unit convention:
        - W/(m2 K) coefficients are added to W/(m2 K) coefficients and W/m2 fluxes are added to W/m2 fluxes.

    Applicability:
        - Use when Formula (4) surface rows should receive construction terms whose external boundary is generated from Formula (9).

    Limitations:
        - Does not check geometry matching between the surface and construction model.

    Raises:
        ValueError: If the external boundary operator contains non-finite internal-surface terms.

    Examples:
        >>> s = InternalSurfaceBalanceInput(1, 10.0, 3.0)
        >>> layer = ConstructionLayer1D(0.1, 1.0, 1.0, 1.0)
        >>> b = ExternalSurfaceBoundaryInput(10.0, 0.0, 0.0, 1.0, 0.0, 0.0, 0.0, 283.15, 283.15, 0.0, 283.15)
        >>> op = build_backward_euler_1d_conduction_operator_with_external_boundary_c(TransientConductionWithExternalBoundaryInput([layer], 3600.0, [0.0], b))
        >>> apply_external_boundary_operator_to_surface_input_c(s, op).additional_surface_temperature_coefficient_w_m2k < 0
        True

    Tests:
        Unit tests:
            - tests/test_external_surface_boundary.py::test_apply_external_boundary_operator_to_surface_terms
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return apply_conduction_operator_to_surface_input_c(surface_input, external_boundary_operator.internal_surface_operator)


def build_surface_air_system_with_external_surface_boundaries_c(
    surface_inputs: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...],
    external_boundary_operator_inputs_by_surface_index: dict[int, TransientConductionWithExternalBoundaryInput],
    air_balance_input: AirBalanceInput,
    solve: bool = True,
) -> SurfaceAirExternalBoundaryBuildResult:
    """
    Summary:
        Build a Formula (10) surface-air system after deriving construction terms from external-surface Formula (9) boundary rows.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2, 6.4.3.3, 6.4.3.6, 6.4.4 and 6.4.5
        Annex: None
        Equation/Table: Formula (3), Formula (4), Formula (9), Formula (10), Formula (11), Formula (12), Formula (13), Formula (19), Formula (26), Formula (27) and Formula (28)
        Audit ID: EQ-52017-003; EQ-52017-004; EQ-52017-009; EQ-52017-010; EQ-52017-011; EQ-52017-012; EQ-52017-013; EQ-52017-019; EQ-52017-026; EQ-52017-027; EQ-52017-028
        Normative status: normative equation basis with documented numerical discretization choice

    Mathematical form:
        external boundary terms -> q_cd operator -> Formula (4) rows -> Formula (10) Pi*theta = Gamma

    Parameters:
        surface_inputs:
            Type: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...]
            Unit: dimensionless
            Meaning: Internal surface rows with area and internal convection terms.
            Valid range: Non-empty sequence with unique one-based surface indices.
            Source: user input or geometry preprocessing
        external_boundary_operator_inputs_by_surface_index:
            Type: dict[int, TransientConductionWithExternalBoundaryInput]
            Unit: dimensionless
            Meaning: Mapping from one-based surface index to construction and external-boundary input.
            Valid range: Keys shall exist in surface_inputs.
            Source: construction and climate preprocessing
        air_balance_input:
            Type: AirBalanceInput
            Unit: dimensionless
            Meaning: Known non-surface terms for the internal-air balance row.
            Valid range: Valid dataclass instance.
            Source: user input or separately audited heat-flow calculations
        solve:
            Type: bool
            Unit: dimensionless
            Meaning: Whether to solve the assembled Formula (10) system immediately.
            Valid range: True or False.
            Source: user input

    Returns:
        Type: SurfaceAirExternalBoundaryBuildResult
        Unit: dimensionless
        Meaning: External-boundary operators, modified surface inputs and downstream surface-air Formula (10) result.

    Assumptions:
        - Each applied construction is one-dimensional and bounded by one internal and one external surface.
        - Air-row terms other than surface convection are supplied explicitly.
        - External boundary coefficients are fixed for the current time step.

    Sign convention:
        - External boundary terms are positive to the external surface.
        - Condensed internal conduction flux is positive to the internal surface.

    Unit convention:
        - No unit conversion is applied; units are explicit in field names.

    Applicability:
        - Use for auditable Formula (10) assembly where external-surface Formula (9) terms are derived rather than a prescribed outer temperature used.

    Limitations:
        - Does not derive shading, solar projection, sky temperature, exterior convection, radiosity, controls, ISO 13370 ground coupling or multi-zone coupling.

    Raises:
        ValueError: If external-boundary operator keys do not match supplied surfaces or if any operator input is invalid.

    Examples:
        >>> s = InternalSurfaceBalanceInput(1, 10.0, 3.0)
        >>> layer = ConstructionLayer1D(0.1, 1.0, 1.0, 1.0)
        >>> b = ExternalSurfaceBoundaryInput(10.0, 0.0, 0.0, 1.0, 0.0, 0.0, 0.0, 283.15, 283.15, 0.0, 283.15)
        >>> op_in = TransientConductionWithExternalBoundaryInput([layer], 3600.0, [0.0], b)
        >>> result = build_surface_air_system_with_external_surface_boundaries_c([s], {1: op_in}, AirBalanceInput(), False)
        >>> 1 in result.external_boundary_operators
        True

    Tests:
        Unit tests:
            - tests/test_external_surface_boundary.py::test_build_surface_air_system_with_external_boundaries_solves
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    surfaces = list(surface_inputs)
    surface_indices = {surface.surface_index for surface in surfaces}
    requested_indices = set(external_boundary_operator_inputs_by_surface_index)
    missing = sorted(requested_indices - surface_indices)
    if missing:
        raise ValueError(f"external boundary operators reference missing surface indices: {missing}")
    operators: dict[int, TransientConductionExternalBoundaryOperator] = {}
    modified_surfaces: list[InternalSurfaceBalanceInput] = []
    for surface in surfaces:
        operator_input = external_boundary_operator_inputs_by_surface_index.get(surface.surface_index)
        if operator_input is None:
            modified_surfaces.append(surface)
            continue
        operator = build_backward_euler_1d_conduction_operator_with_external_boundary_c(operator_input)
        operators[surface.surface_index] = operator
        modified_surfaces.append(apply_external_boundary_operator_to_surface_input_c(surface, operator))
    surface_air_result = build_and_optionally_solve_surface_air_global_balance_c(modified_surfaces, air_balance_input, solve)
    notes = [
        "External surface temperature is solved from Formula (9) terms instead of being prescribed.",
        "The conduction discretization remains a documented backward-Euler one-dimensional finite-volume numerical choice.",
        "Solar projection, sky temperature and external convective coefficients remain explicit input/preprocessing responsibilities.",
    ]
    return SurfaceAirExternalBoundaryBuildResult(operators, modified_surfaces, surface_air_result, notes)


def external_surface_boundary_terms_to_dict(boundary_terms: ExternalSurfaceBoundaryTerms) -> dict[str, Any]:
    """
    Summary:
        Convert external-surface boundary terms to a JSON-serializable dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement for Formula (9) boundary terms
        Audit ID: CL-52017-026; EQ-52017-009
        Normative status: reporting support for normative equations

    Mathematical form:
        dataclass fields -> dictionary

    Parameters:
        boundary_terms:
            Type: ExternalSurfaceBoundaryTerms
            Unit: dimensionless
            Meaning: Boundary terms to serialize.
            Valid range: Valid boundary-terms object.
            Source: build_external_surface_boundary_terms_c

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-serializable dictionary of boundary terms.

    Assumptions:
        - Boundary terms have already been validated during creation.

    Sign convention:
        - Serialized values retain the positive-to-external-surface convention.

    Unit convention:
        - Units are encoded in field names; no conversion is applied.

    Applicability:
        - Use in runner outputs and audit reports for v0.8 external-boundary cases.

    Limitations:
        - Does not round values or simplify the report.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> b = ExternalSurfaceBoundaryTerms(10.0, 0.0, 0.0, 0.0, 0.0, 0.0, 10.0, 'demo')
        >>> external_surface_boundary_terms_to_dict(b)['total_environment_coefficient_w_m2k']
        10.0

    Tests:
        Unit tests:
            - tests/test_external_surface_boundary.py::test_result_serialization_contains_external_boundary_data
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return asdict(boundary_terms)


def external_boundary_operator_to_dict(operator: TransientConductionExternalBoundaryOperator) -> dict[str, Any]:
    """
    Summary:
        Convert a transient-conduction external-boundary operator to a JSON-serializable dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement for Formula (9)-to-Formula (10) operator building
        Audit ID: CL-52017-026; EQ-52017-009; EQ-52017-010
        Normative status: reporting support for normative equations

    Mathematical form:
        nested dataclasses -> dictionary

    Parameters:
        operator:
            Type: TransientConductionExternalBoundaryOperator
            Unit: dimensionless
            Meaning: Operator to serialize.
            Valid range: Valid external-boundary operator.
            Source: build_backward_euler_1d_conduction_operator_with_external_boundary_c

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-serializable dictionary of internal operator and external-boundary diagnostics.

    Assumptions:
        - Operator fields were validated during construction.

    Sign convention:
        - Serialized internal operator retains positive-to-internal-surface q_cd convention.
        - External boundary terms retain positive-to-external-surface convention.

    Unit convention:
        - Units remain encoded in field names; no conversion is applied.

    Applicability:
        - Use in run_case.py outputs and final audit reports for v0.8 examples.

    Limitations:
        - Does not expose the full intermediate matrix used to condense the operator.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> layer = ConstructionLayer1D(0.1, 1.0, 1.0, 1.0)
        >>> b = ExternalSurfaceBoundaryInput(10.0, 0.0, 0.0, 1.0, 0.0, 0.0, 0.0, 283.15, 283.15, 0.0, 283.15)
        >>> op = build_backward_euler_1d_conduction_operator_with_external_boundary_c(TransientConductionWithExternalBoundaryInput([layer], 3600.0, [0.0], b))
        >>> 'external_boundary_terms' in external_boundary_operator_to_dict(op)
        True

    Tests:
        Unit tests:
            - tests/test_external_surface_boundary.py::test_result_serialization_contains_external_boundary_data
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return {
        "internal_surface_operator": transient_conduction_operator_to_dict(operator.internal_surface_operator),
        "external_boundary_terms": external_surface_boundary_terms_to_dict(operator.external_boundary_terms),
        "external_surface_temperature_response_to_internal_surface": operator.external_surface_temperature_response_to_internal_surface,
        "external_surface_temperature_known_part_c": operator.external_surface_temperature_known_part_c,
        "cell_thicknesses_m": list(operator.cell_thicknesses_m),
        "interface_conductances_w_m2k": list(operator.interface_conductances_w_m2k),
        "storage_coefficients_w_m2k": list(operator.storage_coefficients_w_m2k),
        "source_heat_fluxes_w_m2": list(operator.source_heat_fluxes_w_m2),
        "notes": operator.notes,
    }


def surface_air_external_boundary_build_result_to_dict(result: SurfaceAirExternalBoundaryBuildResult) -> dict[str, Any]:
    """
    Summary:
        Convert an external-boundary surface-air build result to a JSON-serializable dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement for Formula (3), Formula (4), Formula (9), Formula (10) and Formulae (11)-(13), (19), (26)-(28)
        Audit ID: CL-52017-026; EQ-52017-003; EQ-52017-004; EQ-52017-009; EQ-52017-010; EQ-52017-011; EQ-52017-012; EQ-52017-013; EQ-52017-019; EQ-52017-026; EQ-52017-027; EQ-52017-028
        Normative status: reporting support for normative equations

    Mathematical form:
        nested dataclass result -> dictionary with external-boundary operators and Formula (10) output

    Parameters:
        result:
            Type: SurfaceAirExternalBoundaryBuildResult
            Unit: dimensionless
            Meaning: Build result to serialize.
            Valid range: Valid result from build_surface_air_system_with_external_surface_boundaries_c.
            Source: external-boundary builder

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-serializable build result.

    Assumptions:
        - The nested surface-air result is serialization-compatible.

    Sign convention:
        - Serialized values preserve the sign convention of each stored operator and system row.

    Unit convention:
        - Units remain encoded in field names; no conversion is performed.

    Applicability:
        - Use in run_case.py and generated reports for v0.8 demonstration cases.

    Limitations:
        - Does not provide a compact engineering report; it exposes raw audit-relevant data.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> s = InternalSurfaceBalanceInput(1, 10.0, 3.0)
        >>> layer = ConstructionLayer1D(0.1, 1.0, 1.0, 1.0)
        >>> b = ExternalSurfaceBoundaryInput(10.0, 0.0, 0.0, 1.0, 0.0, 0.0, 0.0, 283.15, 283.15, 0.0, 283.15)
        >>> op_in = TransientConductionWithExternalBoundaryInput([layer], 3600.0, [0.0], b)
        >>> result = build_surface_air_system_with_external_surface_boundaries_c([s], {1: op_in}, AirBalanceInput(), False)
        >>> 'external_boundary_operators' in surface_air_external_boundary_build_result_to_dict(result)
        True

    Tests:
        Unit tests:
            - tests/test_external_surface_boundary.py::test_result_serialization_contains_external_boundary_data
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    from .coefficient_builder import surface_air_build_result_to_dict

    return {
        "external_boundary_operators": {
            str(index): external_boundary_operator_to_dict(operator)
            for index, operator in sorted(result.external_boundary_operators.items())
        },
        "modified_surface_inputs": [asdict(surface) for surface in result.modified_surface_inputs],
        "surface_air_result": surface_air_build_result_to_dict(result.surface_air_result),
        "notes": list(result.notes),
    }


def _validate_external_boundary_input(boundary_input: ExternalSurfaceBoundaryInput) -> None:
    values = [
        boundary_input.external_convective_coefficient_w_m2k,
        boundary_input.external_air_temperature_c,
        boundary_input.solar_absorptance,
        boundary_input.sunlit_factor,
        boundary_input.direct_irradiance_w_m2,
        boundary_input.diffuse_irradiance_w_m2,
        boundary_input.surface_emissivity,
        boundary_input.longwave_reference_external_air_temperature_k,
        boundary_input.longwave_reference_external_surface_temperature_k,
        boundary_input.sky_view_factor,
        boundary_input.sky_temperature_k,
    ]
    if any(not isfinite(value) for value in values):
        raise ValueError("external boundary input values must be finite.")
    if boundary_input.external_convective_coefficient_w_m2k < 0.0:
        raise ValueError("external_convective_coefficient_w_m2k must be non-negative.")
    for name in ["solar_absorptance", "sunlit_factor", "surface_emissivity", "sky_view_factor"]:
        value = getattr(boundary_input, name)
        if value < 0.0 or value > 1.0:
            raise ValueError(f"{name} must be between 0 and 1.")
    if boundary_input.direct_irradiance_w_m2 < 0.0 or boundary_input.diffuse_irradiance_w_m2 < 0.0:
        raise ValueError("irradiance values must be non-negative.")
    if boundary_input.longwave_reference_external_air_temperature_k <= 0.0 or boundary_input.longwave_reference_external_surface_temperature_k <= 0.0 or boundary_input.sky_temperature_k <= 0.0:
        raise ValueError("thermodynamic temperatures must be greater than zero.")
    if boundary_input.external_air_temperature_c <= -273.15:
        raise ValueError("external_air_temperature_c must be greater than absolute zero.")


def _validate_layer(layer: ConstructionLayer1D) -> None:
    for name in ["thickness_m", "thermal_conductivity_w_mk", "density_kg_m3", "specific_heat_capacity_j_kgk", "source_term_w_m3"]:
        value = getattr(layer, name)
        if not isfinite(value):
            raise ValueError(f"{name} must be finite.")
    if layer.thickness_m <= 0.0:
        raise ValueError("layer thickness_m must be greater than zero.")
    if layer.thermal_conductivity_w_mk <= 0.0:
        raise ValueError("layer thermal_conductivity_w_mk must be greater than zero.")
    if layer.density_kg_m3 <= 0.0:
        raise ValueError("layer density_kg_m3 must be greater than zero.")
    if layer.specific_heat_capacity_j_kgk <= 0.0:
        raise ValueError("layer specific_heat_capacity_j_kgk must be greater than zero.")
    if not isinstance(layer.node_count, int) or isinstance(layer.node_count, bool) or layer.node_count < 1:
        raise ValueError("layer node_count must be an integer greater than or equal to one.")


def _expand_layers_to_cells(layers: list[ConstructionLayer1D]) -> list[dict[str, float]]:
    if not layers:
        raise ValueError("layers must not be empty.")
    cells: list[dict[str, float]] = []
    for layer in layers:
        _validate_layer(layer)
        cell_thickness_m = layer.thickness_m / layer.node_count
        for _ in range(layer.node_count):
            cells.append(
                {
                    "thickness_m": cell_thickness_m,
                    "thermal_conductivity_w_mk": layer.thermal_conductivity_w_mk,
                    "density_kg_m3": layer.density_kg_m3,
                    "specific_heat_capacity_j_kgk": layer.specific_heat_capacity_j_kgk,
                    "source_term_w_m3": layer.source_term_w_m3,
                }
            )
    return cells


def _validate_external_operator_input(operator_input: TransientConductionWithExternalBoundaryInput, cell_count: int) -> None:
    if not isfinite(operator_input.time_interval_s) or operator_input.time_interval_s <= 0.0:
        raise ValueError("time_interval_s must be finite and greater than zero.")
    if operator_input.time_interval_s > 3600.0:
        raise ValueError("time_interval_s must be hourly or subhourly: <= 3600 s.")
    if len(operator_input.previous_node_temperatures_c) != cell_count:
        raise ValueError("previous_node_temperatures_c length must equal the expanded finite-volume cell count.")
    if any(not isfinite(value) for value in operator_input.previous_node_temperatures_c):
        raise ValueError("previous_node_temperatures_c values must be finite.")
    _validate_external_boundary_input(operator_input.external_boundary)


def _interface_conductance(left_cell: dict[str, float] | None, right_cell: dict[str, float] | None) -> float:
    if left_cell is None and right_cell is None:
        raise ValueError("at least one cell must be supplied for an interface conductance.")
    if left_cell is None:
        return right_cell["thermal_conductivity_w_mk"] / (0.5 * right_cell["thickness_m"])
    if right_cell is None:
        return left_cell["thermal_conductivity_w_mk"] / (0.5 * left_cell["thickness_m"])
    resistance_m2k_w = (0.5 * left_cell["thickness_m"] / left_cell["thermal_conductivity_w_mk"]) + (0.5 * right_cell["thickness_m"] / right_cell["thermal_conductivity_w_mk"])
    return 1.0 / resistance_m2k_w


def _assemble_cell_system_with_external_surface(
    operator_input: TransientConductionWithExternalBoundaryInput,
    cells: list[dict[str, float]],
    boundary_terms: ExternalSurfaceBoundaryTerms,
) -> tuple[list[list[float]], list[float], list[float], list[float], list[float], list[float]]:
    n_cells = len(cells)
    n_unknowns = n_cells + 1
    external_surface_index = n_cells
    interface_g = [_interface_conductance(None, cells[0])]
    for i in range(n_cells - 1):
        interface_g.append(_interface_conductance(cells[i], cells[i + 1]))
    interface_g.append(_interface_conductance(cells[-1], None))
    matrix = [[0.0 for _ in range(n_unknowns)] for _ in range(n_unknowns)]
    rhs_known = [0.0 for _ in range(n_unknowns)]
    rhs_surface_coeff = [0.0 for _ in range(n_unknowns)]
    storage: list[float] = []
    sources: list[float] = []
    for i, cell in enumerate(cells):
        storage_i = cell["density_kg_m3"] * cell["specific_heat_capacity_j_kgk"] * cell["thickness_m"] / operator_input.time_interval_s
        source_i = cell["source_term_w_m3"] * cell["thickness_m"]
        storage.append(storage_i)
        sources.append(source_i)
        left_g = interface_g[i]
        right_g = interface_g[i + 1]
        matrix[i][i] = storage_i + left_g + right_g
        rhs_known[i] = storage_i * operator_input.previous_node_temperatures_c[i] + source_i
        if i == 0:
            rhs_surface_coeff[i] += left_g
        else:
            matrix[i][i - 1] = -left_g
        if i == n_cells - 1:
            matrix[i][external_surface_index] = -right_g
        else:
            matrix[i][i + 1] = -right_g
    external_g = interface_g[-1]
    matrix[external_surface_index][n_cells - 1] = -external_g
    matrix[external_surface_index][external_surface_index] = external_g + boundary_terms.total_environment_coefficient_w_m2k
    rhs_known[external_surface_index] = boundary_terms.known_received_heat_flux_w_m2
    return matrix, rhs_known, rhs_surface_coeff, interface_g, storage, sources
