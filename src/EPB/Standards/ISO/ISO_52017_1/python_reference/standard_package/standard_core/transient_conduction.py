"""Transient one-dimensional conduction-operator builders for ISO 52017-1."""

from __future__ import annotations

from dataclasses import asdict, dataclass
from math import isfinite
from typing import Any

from .coefficient_builder import (
    AirBalanceInput,
    InternalSurfaceBalanceInput,
    SurfaceAirCoefficientBuildResult,
    build_and_optionally_solve_surface_air_global_balance_c,
)
from .systems import solve_global_thermal_system_c


@dataclass(frozen=True)
class ConstructionLayer1D:
    """
    Summary:
        Input data structure for one one-dimensional construction layer used by the transient conduction operator.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.1
        Table/Equation: Formula (11) and Formula (12)
        Audit ID: EQ-52017-011; EQ-52017-012

    Fields:
        thickness_m:
            Type: float
            Unit: m
            Meaning: Physical layer thickness in the direction of one-dimensional heat flow.
            Required: yes
            Default: none
            Valid range: > 0
        thermal_conductivity_w_mk:
            Type: float
            Unit: W/(m K)
            Meaning: Constant thermal conductivity of the layer.
            Required: yes
            Default: none
            Valid range: > 0
        density_kg_m3:
            Type: float
            Unit: kg/m3
            Meaning: Constant layer density.
            Required: yes
            Default: none
            Valid range: > 0
        specific_heat_capacity_j_kgk:
            Type: float
            Unit: J/(kg K)
            Meaning: Constant layer specific heat capacity.
            Required: yes
            Default: none
            Valid range: > 0
        node_count:
            Type: int
            Unit: count
            Meaning: Number of finite-volume cells used for this layer.
            Required: no
            Default: 1
            Valid range: >= 1
        source_term_w_m3:
            Type: float
            Unit: W/m3
            Meaning: Uniform volumetric heat source in this layer for the current time step.
            Required: no
            Default: 0.0
            Valid range: finite real number

    Validation:
        - Thickness, conductivity, density and heat capacity shall be positive.
        - node_count shall be at least one.
        - source_term_w_m3 shall be finite.

    Used by:
        - standard_core.transient_conduction.build_backward_euler_1d_conduction_surface_operator_c
        - standard_core.transient_conduction.build_surface_air_system_with_transient_conduction_c
    """

    thickness_m: float
    thermal_conductivity_w_mk: float
    density_kg_m3: float
    specific_heat_capacity_j_kgk: float
    node_count: int = 1
    source_term_w_m3: float = 0.0


@dataclass(frozen=True)
class TransientConductionOperatorInput:
    """
    Summary:
        Input data structure for deriving an internal-surface conduction operator from a one-dimensional construction.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.4 and 6.4.5.1
        Table/Equation: Formula (10), Formula (11) and Formula (12)
        Audit ID: EQ-52017-010; EQ-52017-011; EQ-52017-012

    Fields:
        layers:
            Type: list[ConstructionLayer1D]
            Unit: dimensionless
            Meaning: Ordered construction layers from the internal surface toward the prescribed outer boundary.
            Required: yes
            Default: none
            Valid range: Non-empty list
        time_interval_s:
            Type: float
            Unit: s
            Meaning: Time-step length for the backward-Euler finite-volume storage term.
            Required: yes
            Default: none
            Valid range: > 0 and <= 3600 for ISO 52017-1 hourly/subhourly use
        previous_node_temperatures_c:
            Type: list[float]
            Unit: degC
            Meaning: Temperatures of all finite-volume cells at the previous time step, ordered from inside to outside.
            Required: yes
            Default: none
            Valid range: finite values, length equal to sum(layer.node_count)
        outer_boundary_temperature_c:
            Type: float
            Unit: degC
            Meaning: Prescribed temperature at the outer boundary of the one-dimensional construction operator.
            Required: yes
            Default: none
            Valid range: finite real number
        source_note:
            Type: str
            Unit: dimensionless
            Meaning: Traceability note for the conduction operator.
            Required: no
            Default: empty string
            Valid range: String

    Validation:
        - Layer data and previous-node temperature count shall be consistent.
        - The outer boundary is prescribed explicitly; no external surface convection/radiation is hidden.
        - The time interval shall be positive and no longer than one hour in this scaffold.

    Used by:
        - standard_core.transient_conduction.build_backward_euler_1d_conduction_surface_operator_c
        - standard_core.transient_conduction.build_surface_air_system_with_transient_conduction_c
    """

    layers: list[ConstructionLayer1D]
    time_interval_s: float
    previous_node_temperatures_c: list[float]
    outer_boundary_temperature_c: float
    source_note: str = ""


@dataclass(frozen=True)
class TransientConductionSurfaceOperator:
    """
    Summary:
        Output data structure for a condensed internal-surface heat-flux operator from one-dimensional transient conduction.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.4 and 6.4.5.1
        Table/Equation: Formula (10), Formula (11) and Formula (12)
        Audit ID: EQ-52017-010; EQ-52017-011; EQ-52017-012

    Fields:
        surface_heat_flux_coefficient_w_m2k:
            Type: float
            Unit: W/(m2 K)
            Meaning: Coefficient multiplying the internal surface temperature in q_cd = coefficient * theta_s + known_flux.
            Required: yes
            Default: none
            Valid range: finite real number, commonly non-positive for prescribed cooler outer boundary cases
        surface_known_heat_flux_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Known heat-flux-density term in q_cd = coefficient * theta_s + known_flux.
            Required: yes
            Default: none
            Valid range: finite real number
        node_temperature_response_to_internal_surface:
            Type: list[float]
            Unit: dimensionless
            Meaning: Linear response coefficients a_i in theta_node_i = a_i * theta_s + b_i.
            Required: yes
            Default: none
            Valid range: finite values
        node_temperature_known_part_c:
            Type: list[float]
            Unit: degC
            Meaning: Known parts b_i in theta_node_i = a_i * theta_s + b_i.
            Required: yes
            Default: none
            Valid range: finite values
        cell_thicknesses_m:
            Type: list[float]
            Unit: m
            Meaning: Finite-volume cell thicknesses used by the operator.
            Required: yes
            Default: none
            Valid range: positive values
        interface_conductances_w_m2k:
            Type: list[float]
            Unit: W/(m2 K)
            Meaning: Conductances between left boundary/cells/right boundary per unit area.
            Required: yes
            Default: none
            Valid range: positive values
        storage_coefficients_w_m2k:
            Type: list[float]
            Unit: W/(m2 K)
            Meaning: Per-area backward-Euler storage coefficients rho*c*dx/dt for each cell.
            Required: yes
            Default: none
            Valid range: positive values
        source_heat_fluxes_w_m2:
            Type: list[float]
            Unit: W/m2
            Meaning: Per-area source terms g*dx for each cell.
            Required: yes
            Default: none
            Valid range: finite values
        notes:
            Type: str
            Unit: dimensionless
            Meaning: Traceability and limitation note for the operator.
            Required: yes
            Default: none
            Valid range: Non-empty string

    Validation:
        - All coefficient arrays shall have mutually consistent lengths.
        - The operator shall be treated as a numerical finite-volume choice, not as a standard-mandated discretization.

    Used by:
        - standard_core.transient_conduction.apply_conduction_operator_to_surface_input_c
        - standard_core.transient_conduction.transient_conduction_operator_to_dict
    """

    surface_heat_flux_coefficient_w_m2k: float
    surface_known_heat_flux_w_m2: float
    node_temperature_response_to_internal_surface: list[float]
    node_temperature_known_part_c: list[float]
    cell_thicknesses_m: list[float]
    interface_conductances_w_m2k: list[float]
    storage_coefficients_w_m2k: list[float]
    source_heat_fluxes_w_m2: list[float]
    notes: str


@dataclass(frozen=True)
class SurfaceTransientConductionBuildResult:
    """
    Summary:
        Output data structure for a surface-air Formula (10) build with transient conduction operators applied.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2, 6.4.3.3, 6.4.4 and 6.4.5.1
        Table/Equation: Formula (3), Formula (4), Formula (10), Formula (11), Formula (12) and Formula (13)
        Audit ID: EQ-52017-003; EQ-52017-004; EQ-52017-010; EQ-52017-011; EQ-52017-012; EQ-52017-013

    Fields:
        conduction_operators:
            Type: dict[int, TransientConductionSurfaceOperator]
            Unit: dimensionless
            Meaning: Conduction operators keyed by one-based surface index.
            Required: yes
            Default: none
            Valid range: Keys shall match surface rows where transient conduction is applied.
        modified_surface_inputs:
            Type: list[InternalSurfaceBalanceInput]
            Unit: dimensionless
            Meaning: Surface-row inputs after adding conduction coefficient and known flux terms.
            Required: yes
            Default: none
            Valid range: Non-empty list
        surface_air_result:
            Type: SurfaceAirCoefficientBuildResult
            Unit: dimensionless
            Meaning: Downstream Formula (10) build result from standard_core.coefficient_builder.
            Required: yes
            Default: none
            Valid range: Valid build result
        notes:
            Type: list[str]
            Unit: dimensionless
            Meaning: Traceability notes for the conduction augmentation.
            Required: yes
            Default: none
            Valid range: List of strings

    Validation:
        - All applied operators shall target existing internal surface indices.
        - Surface inputs shall retain explicit units and no hidden unit conversion shall occur.

    Used by:
        - standard_core.transient_conduction.build_surface_air_system_with_transient_conduction_c
        - standard_core.transient_conduction.surface_transient_conduction_build_result_to_dict
    """

    conduction_operators: dict[int, TransientConductionSurfaceOperator]
    modified_surface_inputs: list[InternalSurfaceBalanceInput]
    surface_air_result: SurfaceAirCoefficientBuildResult
    notes: list[str]


def build_backward_euler_1d_conduction_surface_operator_c(operator_input: TransientConductionOperatorInput) -> TransientConductionSurfaceOperator:
    """
    Summary:
        Build a condensed internal-surface heat-flux operator for one-dimensional transient conduction.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.4 and 6.4.5.1
        Annex: None
        Equation/Table: Formula (10), Formula (11) and Formula (12)
        Audit ID: EQ-52017-010; EQ-52017-011; EQ-52017-012
        Normative status: normative equation basis with documented numerical discretization choice

    Mathematical form:
        backward-Euler finite-volume cells solve A*T = b0 + b1*theta_s; q_cd = G0*(T1 - theta_s)

    Parameters:
        operator_input:
            Type: TransientConductionOperatorInput
            Unit: dimensionless
            Meaning: Layer, time-step, previous-temperature and prescribed outer-boundary data.
            Valid range: Validated dataclass with at least one cell.
            Source: user input, geometry/construction preprocessing, or application standard

    Returns:
        Type: TransientConductionSurfaceOperator
        Unit: mixed
        Meaning: Condensed q_cd operator for insertion into an internal-surface balance row.

    Assumptions:
        - Heat flow is one-dimensional and perpendicular to the building element.
        - Material conductivity, density and specific heat capacity are constant within each finite-volume cell.
        - Backward Euler is used as an explicit package numerical choice; ISO 52017-1 does not prescribe this discretization.
        - The outer boundary temperature is prescribed by the caller and external surface physics are not hidden.

    Sign convention:
        - The returned q_cd is positive when heat is received by the internal surface from the construction.
        - q_cd = surface_heat_flux_coefficient_w_m2k * theta_surface_c + surface_known_heat_flux_w_m2.

    Unit convention:
        - Per-area conductances are W/(m2 K), storage coefficients are W/(m2 K), and heat fluxes are W/m2.
        - No conversion between seconds and hours is performed.

    Applicability:
        - Applicable as a coefficient-builder scaffold for Formula (4) internal-surface rows in hourly/subhourly calculations.

    Limitations:
        - Does not model external convection/radiation, moisture coupling, temperature-dependent properties, two-dimensional effects, ground coupling or multi-zone coupling.

    Raises:
        ValueError: If layer data, time step, previous temperatures or boundary temperature are invalid.

    Examples:
        >>> layer = ConstructionLayer1D(0.1, 1.0, 1.0, 1.0, node_count=1)
        >>> inp = TransientConductionOperatorInput([layer], 1.0e12, [0.0], 0.0)
        >>> op = build_backward_euler_1d_conduction_surface_operator_c(inp)
        >>> round(op.surface_heat_flux_coefficient_w_m2k, 6)
        -10.0

    Tests:
        Unit tests:
            - tests/test_transient_conduction_operator.py::test_backward_euler_operator_approaches_steady_single_layer_conductance
            - tests/test_transient_conduction_operator.py::test_backward_euler_operator_includes_storage_known_part
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    cells = _expand_layers_to_cells(operator_input.layers)
    _validate_operator_input(operator_input, len(cells))
    matrix, rhs_known, rhs_surface_coeff, interface_g, storage, sources = _assemble_cell_system(operator_input, cells)
    known_part = solve_global_thermal_system_c(matrix, rhs_known)
    surface_response = solve_global_thermal_system_c(matrix, rhs_surface_coeff)
    first_boundary_conductance_w_m2k = interface_g[0]
    surface_heat_flux_coefficient_w_m2k = first_boundary_conductance_w_m2k * (surface_response[0] - 1.0)
    surface_known_heat_flux_w_m2 = first_boundary_conductance_w_m2k * known_part[0]
    notes = operator_input.source_note or (
        "Backward-Euler one-dimensional finite-volume conduction operator. This is an auditable numerical choice "
        "for Formulae (11)-(12), not a standard-mandated full construction solver."
    )
    return TransientConductionSurfaceOperator(
        surface_heat_flux_coefficient_w_m2k=surface_heat_flux_coefficient_w_m2k,
        surface_known_heat_flux_w_m2=surface_known_heat_flux_w_m2,
        node_temperature_response_to_internal_surface=surface_response,
        node_temperature_known_part_c=known_part,
        cell_thicknesses_m=[cell["thickness_m"] for cell in cells],
        interface_conductances_w_m2k=interface_g,
        storage_coefficients_w_m2k=storage,
        source_heat_fluxes_w_m2=sources,
        notes=notes,
    )


def apply_conduction_operator_to_surface_input_c(surface_input: InternalSurfaceBalanceInput, conduction_operator: TransientConductionSurfaceOperator) -> InternalSurfaceBalanceInput:
    """
    Summary:
        Add a transient conduction heat-flux operator to one internal-surface balance input.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.3, 6.4.4 and 6.4.5.1
        Annex: None
        Equation/Table: Formula (4), Formula (10), Formula (11) and Formula (12)
        Audit ID: EQ-52017-004; EQ-52017-010; EQ-52017-011; EQ-52017-012
        Normative status: normative equation basis with documented numerical discretization choice

    Mathematical form:
        q_cd = c_cond*theta_s + q_cond_known; add c_cond and q_cond_known to the Formula (4) row inputs

    Parameters:
        surface_input:
            Type: InternalSurfaceBalanceInput
            Unit: dimensionless
            Meaning: Existing surface balance input containing convection and any other explicit surface terms.
            Valid range: Validated by the downstream coefficient builder.
            Source: user input or preprocessing
        conduction_operator:
            Type: TransientConductionSurfaceOperator
            Unit: dimensionless
            Meaning: Condensed one-dimensional transient conduction operator for the same surface.
            Valid range: finite coefficient and known heat flux.
            Source: build_backward_euler_1d_conduction_surface_operator_c

    Returns:
        Type: InternalSurfaceBalanceInput
        Unit: dimensionless
        Meaning: New surface input with conduction added to additional_surface_temperature_coefficient_w_m2k and known_heat_flux_to_surface_w_m2.

    Assumptions:
        - The operator and surface input refer to the same internal surface and time step.
        - Existing additional coefficients remain application-supplied and are not reinterpreted.

    Sign convention:
        - Positive conduction known flux is positive to the internal surface.
        - The coefficient is inserted directly into the Formula (4) residual form used by coefficient_builder.

    Unit convention:
        - The function adds W/(m2 K) coefficients to W/(m2 K) coefficients and W/m2 fluxes to W/m2 fluxes.

    Applicability:
        - Use when Formula (4) surface rows should receive derived one-dimensional conduction terms before Formula (10) assembly.

    Limitations:
        - Does not check geometry matching between the surface area and construction model.

    Raises:
        ValueError: If the conduction operator contains non-finite values.

    Examples:
        >>> s = InternalSurfaceBalanceInput(1, 10.0, 3.0)
        >>> op = TransientConductionSurfaceOperator(-10.0, 200.0, [0.5], [10.0], [0.1], [20.0, 20.0], [0.0], [0.0], 'demo')
        >>> apply_conduction_operator_to_surface_input_c(s, op).known_heat_flux_to_surface_w_m2
        200.0

    Tests:
        Unit tests:
            - tests/test_transient_conduction_operator.py::test_apply_conduction_operator_to_surface_terms
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not isfinite(conduction_operator.surface_heat_flux_coefficient_w_m2k):
        raise ValueError("conduction operator coefficient must be finite.")
    if not isfinite(conduction_operator.surface_known_heat_flux_w_m2):
        raise ValueError("conduction operator known heat flux must be finite.")
    combined_note = "; ".join(
        part for part in [surface_input.source_note, "Transient conduction operator from Formulae (11)-(12) added to Formula (4) row."] if part
    )
    return InternalSurfaceBalanceInput(
        surface_index=surface_input.surface_index,
        area_m2=surface_input.area_m2,
        convective_coefficient_w_m2k=surface_input.convective_coefficient_w_m2k,
        additional_surface_temperature_coefficient_w_m2k=(
            surface_input.additional_surface_temperature_coefficient_w_m2k
            + conduction_operator.surface_heat_flux_coefficient_w_m2k
        ),
        known_heat_flux_to_surface_w_m2=surface_input.known_heat_flux_to_surface_w_m2
        + conduction_operator.surface_known_heat_flux_w_m2,
        source_note=combined_note,
    )


def build_surface_air_system_with_transient_conduction_c(
    surface_inputs: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...],
    conduction_operator_inputs_by_surface_index: dict[int, TransientConductionOperatorInput],
    air_balance_input: AirBalanceInput,
    solve: bool = True,
) -> SurfaceTransientConductionBuildResult:
    """
    Summary:
        Build a surface-air Formula (10) system after deriving surface conduction terms from one-dimensional transient operators.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2, 6.4.3.3, 6.4.4, 6.4.5.1 and 6.4.5.2.2
        Annex: None
        Equation/Table: Formula (3), Formula (4), Formula (10), Formula (11), Formula (12) and Formula (13)
        Audit ID: EQ-52017-003; EQ-52017-004; EQ-52017-010; EQ-52017-011; EQ-52017-012; EQ-52017-013
        Normative status: normative equation basis with documented numerical discretization choice

    Mathematical form:
        layers + previous temperatures -> q_cd operator; q_cd + q_c + known terms -> Pi*theta = Gamma

    Parameters:
        surface_inputs:
            Type: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...]
            Unit: dimensionless
            Meaning: Surface rows with explicit convection and optional non-conduction surface terms.
            Valid range: Non-empty sequence with unique surface indices.
            Source: user input or geometry preprocessing
        conduction_operator_inputs_by_surface_index:
            Type: dict[int, TransientConductionOperatorInput]
            Unit: dimensionless
            Meaning: Mapping from one-based surface index to a construction transient conduction operator input.
            Valid range: Keys shall exist in surface_inputs.
            Source: construction preprocessing
        air_balance_input:
            Type: AirBalanceInput
            Unit: dimensionless
            Meaning: Known air-node terms for the Formula (3) row.
            Valid range: Valid dataclass instance.
            Source: user input or separately audited heat-flow calculations
        solve:
            Type: bool
            Unit: dimensionless
            Meaning: Whether to solve the assembled Formula (10) system immediately.
            Valid range: True or False.
            Source: user input

    Returns:
        Type: SurfaceTransientConductionBuildResult
        Unit: dimensionless
        Meaning: Conduction operators, modified surface rows and downstream surface-air build result.

    Assumptions:
        - One-dimensional conduction operators are built independently per surface.
        - The outer boundary temperature of each operator is prescribed explicitly by the input.
        - Air-row terms other than surface convection are supplied separately.

    Sign convention:
        - Conduction flux is positive to the internal surface before it is added to the surface-row residual.
        - Downstream system assembly uses Pi*theta = Gamma.

    Unit convention:
        - No unit conversion is applied; inputs must use m, s, W, W/m2, W/(m2 K), kg/m3 and J/(kg K).

    Applicability:
        - Use for the v0.7 auditable coefficient-builder scaffold where construction conduction is derived but other physics remain explicit.

    Limitations:
        - Does not derive radiative, solar, ventilation, ground, external surface or control coefficients.

    Raises:
        ValueError: If conduction operators target non-existing surface indices or any operator input is invalid.

    Examples:
        >>> s = InternalSurfaceBalanceInput(1, 10.0, 3.0)
        >>> layer = ConstructionLayer1D(0.1, 1.0, 1.0, 1.0)
        >>> op_in = TransientConductionOperatorInput([layer], 1.0e12, [20.0], 20.0)
        >>> result = build_surface_air_system_with_transient_conduction_c([s], {1: op_in}, AirBalanceInput(), True)
        >>> result.surface_air_result.system.unknown_labels
        ['theta_is_1_c', 'theta_int_a_c']

    Tests:
        Unit tests:
            - tests/test_transient_conduction_operator.py::test_build_surface_air_system_with_transient_conduction_solves_equilibrium
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    surfaces = list(surface_inputs)
    surface_indices = {surface.surface_index for surface in surfaces}
    unknown_indices = set(conduction_operator_inputs_by_surface_index)
    missing = sorted(unknown_indices - surface_indices)
    if missing:
        raise ValueError(f"conduction operators reference missing surface indices: {missing}")
    conduction_operators: dict[int, TransientConductionSurfaceOperator] = {}
    modified_surfaces: list[InternalSurfaceBalanceInput] = []
    for surface in surfaces:
        operator_input = conduction_operator_inputs_by_surface_index.get(surface.surface_index)
        if operator_input is None:
            modified_surfaces.append(surface)
            continue
        operator = build_backward_euler_1d_conduction_surface_operator_c(operator_input)
        conduction_operators[surface.surface_index] = operator
        modified_surfaces.append(apply_conduction_operator_to_surface_input_c(surface, operator))
    surface_air_result = build_and_optionally_solve_surface_air_global_balance_c(modified_surfaces, air_balance_input, solve)
    notes = [
        "Transient conduction operators use a backward-Euler one-dimensional finite-volume numerical choice.",
        "Other non-conduction surface terms and all non-surface air terms remain explicit inputs.",
    ]
    return SurfaceTransientConductionBuildResult(
        conduction_operators=conduction_operators,
        modified_surface_inputs=modified_surfaces,
        surface_air_result=surface_air_result,
        notes=notes,
    )


def transient_conduction_operator_to_dict(operator: TransientConductionSurfaceOperator) -> dict[str, Any]:
    """
    Summary:
        Convert a transient conduction surface operator to a JSON-serializable dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement for procedures using Formulae (10)-(12)
        Audit ID: CL-52017-026; EQ-52017-010; EQ-52017-011; EQ-52017-012
        Normative status: reporting support for normative equations

    Mathematical form:
        dataclass fields -> dictionary

    Parameters:
        operator:
            Type: TransientConductionSurfaceOperator
            Unit: dimensionless
            Meaning: Operator to serialize.
            Valid range: Valid operator object.
            Source: build_backward_euler_1d_conduction_surface_operator_c

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-serializable operator data.

    Assumptions:
        - Operator fields are already validated when the operator was created.

    Sign convention:
        - Serialized coefficient and known flux keep the q_cd sign convention of the operator.

    Unit convention:
        - Units are reflected in field names; no unit conversion is performed.

    Applicability:
        - Use in runner outputs and audit reports for v0.7 transient-conduction cases.

    Limitations:
        - Does not reduce or round numerical precision.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> op = TransientConductionSurfaceOperator(-1.0, 2.0, [0.5], [1.0], [0.1], [2.0, 2.0], [1.0], [0.0], 'demo')
        >>> transient_conduction_operator_to_dict(op)['surface_known_heat_flux_w_m2']
        2.0

    Tests:
        Unit tests:
            - tests/test_transient_conduction_operator.py::test_result_serialization_contains_conduction_operator_data
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return asdict(operator)


def surface_transient_conduction_build_result_to_dict(result: SurfaceTransientConductionBuildResult) -> dict[str, Any]:
    """
    Summary:
        Convert a transient-conduction surface-air build result to a JSON-serializable dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement for procedures using Formulae (3), (4), (10)-(13)
        Audit ID: CL-52017-026; EQ-52017-003; EQ-52017-004; EQ-52017-010; EQ-52017-011; EQ-52017-012; EQ-52017-013
        Normative status: reporting support for normative equations

    Mathematical form:
        nested dataclass result -> dictionary with conduction operators and Formula (10) system output

    Parameters:
        result:
            Type: SurfaceTransientConductionBuildResult
            Unit: dimensionless
            Meaning: Build result to serialize.
            Valid range: Valid result from build_surface_air_system_with_transient_conduction_c.
            Source: transient-conduction builder

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-serializable build result.

    Assumptions:
        - The nested surface-air result uses coefficient_builder serialization-compatible dataclasses.

    Sign convention:
        - The serialized values preserve the sign convention of each stored operator and system row.

    Unit convention:
        - Units are reflected in field names; no unit conversion is performed.

    Applicability:
        - Use in run_case.py and generated reports for v0.7 demonstration cases.

    Limitations:
        - Does not provide a compact engineering report; it exposes raw audit-relevant data.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> s = InternalSurfaceBalanceInput(1, 10.0, 3.0)
        >>> layer = ConstructionLayer1D(0.1, 1.0, 1.0, 1.0)
        >>> op_in = TransientConductionOperatorInput([layer], 1.0e12, [20.0], 20.0)
        >>> result = build_surface_air_system_with_transient_conduction_c([s], {1: op_in}, AirBalanceInput(), False)
        >>> 'conduction_operators' in surface_transient_conduction_build_result_to_dict(result)
        True

    Tests:
        Unit tests:
            - tests/test_transient_conduction_operator.py::test_result_serialization_contains_conduction_operator_data
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    from .coefficient_builder import surface_air_build_result_to_dict

    return {
        "conduction_operators": {
            str(index): transient_conduction_operator_to_dict(operator)
            for index, operator in sorted(result.conduction_operators.items())
        },
        "modified_surface_inputs": [asdict(surface) for surface in result.modified_surface_inputs],
        "surface_air_result": surface_air_build_result_to_dict(result.surface_air_result),
        "notes": list(result.notes),
    }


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


def _validate_operator_input(operator_input: TransientConductionOperatorInput, cell_count: int) -> None:
    if not isfinite(operator_input.time_interval_s) or operator_input.time_interval_s <= 0.0:
        raise ValueError("time_interval_s must be finite and greater than zero.")
    if operator_input.time_interval_s > 3600.0:
        raise ValueError("time_interval_s must be hourly or subhourly: <= 3600 s.")
    if not isfinite(operator_input.outer_boundary_temperature_c):
        raise ValueError("outer_boundary_temperature_c must be finite.")
    if len(operator_input.previous_node_temperatures_c) != cell_count:
        raise ValueError("previous_node_temperatures_c length must equal the expanded finite-volume cell count.")
    if any(not isfinite(value) for value in operator_input.previous_node_temperatures_c):
        raise ValueError("previous_node_temperatures_c values must be finite.")


def _interface_conductance(left_cell: dict[str, float] | None, right_cell: dict[str, float] | None) -> float:
    if left_cell is None and right_cell is None:
        raise ValueError("at least one cell must be supplied for an interface conductance.")
    if left_cell is None:
        return right_cell["thermal_conductivity_w_mk"] / (0.5 * right_cell["thickness_m"])
    if right_cell is None:
        return left_cell["thermal_conductivity_w_mk"] / (0.5 * left_cell["thickness_m"])
    resistance_m2k_w = (0.5 * left_cell["thickness_m"] / left_cell["thermal_conductivity_w_mk"]) + (
        0.5 * right_cell["thickness_m"] / right_cell["thermal_conductivity_w_mk"]
    )
    return 1.0 / resistance_m2k_w


def _assemble_cell_system(
    operator_input: TransientConductionOperatorInput,
    cells: list[dict[str, float]],
) -> tuple[list[list[float]], list[float], list[float], list[float], list[float], list[float]]:
    n = len(cells)
    interface_g = [_interface_conductance(None, cells[0])]
    for i in range(n - 1):
        interface_g.append(_interface_conductance(cells[i], cells[i + 1]))
    interface_g.append(_interface_conductance(cells[-1], None))

    matrix = [[0.0 for _ in range(n)] for _ in range(n)]
    rhs_known = [0.0 for _ in range(n)]
    rhs_surface_coeff = [0.0 for _ in range(n)]
    storage = []
    sources = []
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
        if i == n - 1:
            rhs_known[i] += right_g * operator_input.outer_boundary_temperature_c
        else:
            matrix[i][i + 1] = -right_g
    return matrix, rhs_known, rhs_surface_coeff, interface_g, storage, sources
