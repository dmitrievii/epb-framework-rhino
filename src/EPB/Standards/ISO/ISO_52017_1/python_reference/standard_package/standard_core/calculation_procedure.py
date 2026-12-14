"""Non-monolithic ISO 52017-1 calculation-procedure scaffold."""

from __future__ import annotations

from dataclasses import asdict, dataclass
from typing import Any

from .convection import surface_convective_flux_w_m2
from .temperatures import mean_radiant_temperature_c, operative_temperature_c
from .ventilation import latent_ventilation_heat_flow_w, sensible_ventilation_heat_flow_w

ALLOWED_BOUNDARY_CONDITION_TYPES = {
    "similar_zone",
    "defined_adjacent_temperature",
    "thermally_unconditioned_space",
    "ground_iso13370",
    "multi_zone_required",
}

ALLOWED_CALCULATION_PERIOD_TYPES = {"annual_cycle", "short_cycle"}


@dataclass(frozen=True)
class ProcedureScaffoldConfig:
    """
    Summary:
        Configuration data structure for the ISO 52017-1 generic calculation-procedure scaffold.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.7 and 6.4.8
        Table/Equation: Calculation steps and boundary-condition procedure
        Audit ID: CL-52017-022; CL-52017-023

    Fields:
        time_interval_s:
            Type: float
            Unit: s
            Meaning: Calculation time interval for hourly or subhourly procedure scaffolding.
            Required: yes
            Default: none
            Valid range: 0 < time_interval_s <= 3600
        calculation_period_type:
            Type: str
            Unit: dimensionless
            Meaning: Period type used to classify the initialization approach.
            Required: yes
            Default: none
            Valid range: annual_cycle or short_cycle
        initialization_cycle_repetitions:
            Type: int
            Unit: count
            Meaning: Number of repeated short-cycle initialization passes before actual results are tagged.
            Required: yes for short_cycle
            Default: 0 for annual-cycle scaffold
            Valid range: >= 0
        boundary_condition_type:
            Type: str
            Unit: dimensionless
            Meaning: Boundary-condition category for the single-zone scaffold.
            Required: yes
            Default: none
            Valid range: similar_zone, defined_adjacent_temperature, thermally_unconditioned_space, ground_iso13370, multi_zone_required
        load_solution_mode:
            Type: str
            Unit: dimensionless
            Meaning: Declared handling of sensible heating/cooling loads in the current scaffold.
            Required: yes
            Default: given_as_input
            Valid range: explicit user/application mode string
        moisture_solution_mode:
            Type: str
            Unit: dimensionless
            Meaning: Declared handling of humidification/dehumidification moisture loads in the current scaffold.
            Required: yes
            Default: given_as_input
            Valid range: explicit user/application mode string

    Validation:
        - time_interval_s shall represent an hourly or subhourly interval.
        - boundary_condition_type shall be one of the documented Clause 6.4.8 categories.
        - short_cycle initialization shall not silently infer convergence.

    Used by:
        - standard_core.calculation_procedure.run_calculation_procedure_scaffold
        - standard_core.runner_support.run_case_file
    """

    time_interval_s: float
    calculation_period_type: str
    initialization_cycle_repetitions: int
    boundary_condition_type: str
    load_solution_mode: str = "given_as_input"
    moisture_solution_mode: str = "given_as_input"


@dataclass(frozen=True)
class ProcedureTimeStepInput:
    """
    Summary:
        Input data structure for one scaffolded ISO 52017-1 calculation time interval.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.3, 6.4.3.1, 6.4.5.2.2 and 6.4.5.8
        Table/Equation: Table 3, Formulae (1), (2), (13), (32), (33)
        Audit ID: TB-52017-005; EQ-52017-001; EQ-52017-002; EQ-52017-013; EQ-52017-032; EQ-52017-033

    Fields:
        time_index:
            Type: int
            Unit: count
            Meaning: Zero-based time-step index in the supplied actual sequence.
            Required: yes
            Default: none
            Valid range: >= 0
        air_fraction:
            Type: float
            Unit: dimensionless
            Meaning: Fraction of air temperature in operative-temperature calculation.
            Required: yes
            Default: none
            Valid range: 0 <= value <= 1
        internal_air_temperature_c:
            Type: float
            Unit: degC
            Meaning: Internal air temperature for this scaffolded interval.
            Required: yes
            Default: none
            Valid range: finite real number
        surface_temperatures_c:
            Type: list[float]
            Unit: degC
            Meaning: Internal surface temperatures for mean radiant temperature.
            Required: yes
            Default: none
            Valid range: finite real numbers
        surface_areas_m2:
            Type: list[float]
            Unit: m2
            Meaning: Areas corresponding to the surface temperature list.
            Required: yes
            Default: none
            Valid range: non-negative values with positive total
        convective_coefficient_w_m2k:
            Type: float
            Unit: W/(m2 K)
            Meaning: Convective heat-transfer coefficient for the selected surface.
            Required: yes
            Default: none
            Valid range: >= 0
        surface_temperature_c:
            Type: float
            Unit: degC
            Meaning: Surface temperature for the selected convective-flux calculation.
            Required: yes
            Default: none
            Valid range: finite real number
        adjacent_air_temperature_c:
            Type: float
            Unit: degC
            Meaning: Adjacent air temperature for the selected convective-flux calculation.
            Required: yes
            Default: none
            Valid range: finite real number
        specific_heat_capacity_air_j_kgk:
            Type: float
            Unit: J/(kg K)
            Meaning: Specific heat capacity of dry air used for ventilation heat flow.
            Required: yes
            Default: none
            Valid range: >= 0
        dry_air_density_kg_m3:
            Type: float
            Unit: kg/m3
            Meaning: Density of dry air used for ventilation heat flow.
            Required: yes
            Default: none
            Valid range: >= 0
        volume_air_flow_rate_m3_s:
            Type: float
            Unit: m3/s
            Meaning: Volume flow rate entering the zone.
            Required: yes
            Default: none
            Valid range: >= 0
        supply_air_temperature_c:
            Type: float
            Unit: degC
            Meaning: Supply air temperature for sensible ventilation heat flow.
            Required: yes
            Default: none
            Valid range: finite real number
        latent_heat_of_vaporization_j_kg:
            Type: float
            Unit: J/kg
            Meaning: Latent heat of water evaporation used for latent ventilation heat flow.
            Required: yes
            Default: none
            Valid range: >= 0
        supply_moisture_content_kg_kg:
            Type: float
            Unit: kg/kg(dry air)
            Meaning: Moisture content of entering air.
            Required: yes
            Default: none
            Valid range: >= 0
        internal_moisture_content_kg_kg:
            Type: float
            Unit: kg/kg(dry air)
            Meaning: Internal air moisture content.
            Required: yes
            Default: none
            Valid range: >= 0

    Validation:
        - surface_temperatures_c and surface_areas_m2 shall have equal lengths.
        - Unit suffixes in field names define the accepted input units.
        - No state-propagation or numerical conduction discretization is inferred from this data structure.

    Used by:
        - standard_core.calculation_procedure.run_single_timestep_scaffold
        - standard_core.calculation_procedure.run_calculation_procedure_scaffold
    """

    time_index: int
    air_fraction: float
    internal_air_temperature_c: float
    surface_temperatures_c: list[float]
    surface_areas_m2: list[float]
    convective_coefficient_w_m2k: float
    surface_temperature_c: float
    adjacent_air_temperature_c: float
    specific_heat_capacity_air_j_kgk: float
    dry_air_density_kg_m3: float
    volume_air_flow_rate_m3_s: float
    supply_air_temperature_c: float
    latent_heat_of_vaporization_j_kg: float
    supply_moisture_content_kg_kg: float
    internal_moisture_content_kg_kg: float


@dataclass(frozen=True)
class ProcedureTimeStepResult:
    """
    Summary:
        Output data structure for one scaffolded ISO 52017-1 calculation time interval.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.1, 6.4.7 and 7.1
        Table/Equation: Table 2 output quantities and calculation report requirement
        Audit ID: TB-52017-004; CL-52017-022; CL-52017-026

    Fields:
        time_index:
            Type: int
            Unit: count
            Meaning: Time-step index in the actual sequence.
            Required: yes
            Default: none
            Valid range: >= 0
        phase:
            Type: str
            Unit: dimensionless
            Meaning: Whether the result belongs to initialization or actual calculation phase.
            Required: yes
            Default: none
            Valid range: initialization or actual
        mean_radiant_temperature_c:
            Type: float
            Unit: degC
            Meaning: Area-weighted internal mean radiant temperature for this scaffolded interval.
            Required: yes
            Default: none
            Valid range: finite real number
        operative_temperature_c:
            Type: float
            Unit: degC
            Meaning: Weighted operative temperature for this scaffolded interval.
            Required: yes
            Default: none
            Valid range: finite real number
        surface_convective_flux_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Surface convective heat-flow density for this scaffolded interval.
            Required: yes
            Default: none
            Valid range: finite real number
        sensible_ventilation_heat_flow_w:
            Type: float
            Unit: W
            Meaning: Sensible ventilation heat flow for this scaffolded interval.
            Required: yes
            Default: none
            Valid range: finite real number
        latent_ventilation_heat_flow_w:
            Type: float
            Unit: W
            Meaning: Latent ventilation heat flow for this scaffolded interval.
            Required: yes
            Default: none
            Valid range: finite real number
        procedure_notes:
            Type: list[str]
            Unit: dimensionless
            Meaning: Explicit notes on scaffold limitations and external references.
            Required: yes
            Default: none
            Valid range: list of strings

    Validation:
        - Results shall be derived by calling already-audited equation kernels.
        - phase shall distinguish initialization from actual calculation output.

    Used by:
        - standard_core.calculation_procedure.run_single_timestep_scaffold
        - standard_core.calculation_procedure.run_calculation_procedure_scaffold
    """

    time_index: int
    phase: str
    mean_radiant_temperature_c: float
    operative_temperature_c: float
    surface_convective_flux_w_m2: float
    sensible_ventilation_heat_flow_w: float
    latent_ventilation_heat_flow_w: float
    procedure_notes: list[str]


@dataclass(frozen=True)
class ProcedureScaffoldResult:
    """
    Summary:
        Output data structure for the ISO 52017-1 v0.6 generic calculation-procedure scaffold.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.7, 6.4.8 and 7.1
        Table/Equation: Calculation steps, boundary conditions and calculation report requirement
        Audit ID: CL-52017-022; CL-52017-023; CL-52017-026

    Fields:
        status:
            Type: str
            Unit: dimensionless
            Meaning: Execution status of the scaffold.
            Required: yes
            Default: none
            Valid range: completed_calculation_procedure_scaffold
        initialization_strategy:
            Type: str
            Unit: dimensionless
            Meaning: Explicit classification of the starting-condition treatment.
            Required: yes
            Default: none
            Valid range: annual_preceding_period_required or short_cycle_repetition_used
        boundary_condition_status:
            Type: str
            Unit: dimensionless
            Meaning: Explicit classification of the selected boundary-condition category.
            Required: yes
            Default: none
            Valid range: supported_scaffold, external_reference_required or multi_zone_solver_required
        actual_time_step_results:
            Type: list[dict[str, object]]
            Unit: dimensionless
            Meaning: Machine-readable actual-period results.
            Required: yes
            Default: none
            Valid range: JSON-serializable dictionaries
        initialization_time_step_results:
            Type: list[dict[str, object]]
            Unit: dimensionless
            Meaning: Machine-readable initialization-period scaffold results.
            Required: yes
            Default: none
            Valid range: JSON-serializable dictionaries
        procedure_notes:
            Type: list[str]
            Unit: dimensionless
            Meaning: Explicit notes on assumptions, scope and limitations.
            Required: yes
            Default: none
            Valid range: list of strings

    Validation:
        - Actual and initialization results shall be separated explicitly.
        - The result shall not claim complete ISO 52016-1 application-method behaviour.

    Used by:
        - standard_core.calculation_procedure.run_calculation_procedure_scaffold
        - standard_core.runner_support.run_case_file
    """

    status: str
    initialization_strategy: str
    boundary_condition_status: str
    actual_time_step_results: list[dict[str, Any]]
    initialization_time_step_results: list[dict[str, Any]]
    procedure_notes: list[str]


def validate_time_interval_s(time_interval_s: float) -> float:
    """
    Summary:
        Validate that a calculation time interval is hourly or subhourly.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.2 and 6.4.1
        Annex: None
        Equation/Table: Applicable time interval
        Audit ID: CL-52017-006; CL-52017-009
        Normative status: normative

    Mathematical form:
        accept interval if 0 < delta_t <= 3600 s

    Parameters:
        time_interval_s:
            Type: float
            Unit: s
            Meaning: Candidate calculation time interval.
            Valid range: 0 < time_interval_s <= 3600.
            Source: user input or application standard

    Returns:
        Type: float
        Unit: s
        Meaning: Validated calculation time interval.

    Assumptions:
        - Hourly means 3600 s and subhourly means values below 3600 s.
        - The function checks interval class only; it does not define the calculation period length.

    Sign convention:
        - No heat-flow sign convention is applied.

    Unit convention:
        - The input is seconds and is not converted from hours.

    Applicability:
        - Use before running any ISO 52017-1 hourly/subhourly procedure scaffold.

    Limitations:
        - Does not verify numerical stability of a selected discretization.

    Raises:
        ValueError: If the interval is not positive or exceeds one hour.

    Examples:
        >>> validate_time_interval_s(3600.0)
        3600.0

    Tests:
        Unit tests:
            - tests/test_calculation_procedure.py::test_validate_time_interval_accepts_hourly_and_subhourly
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if time_interval_s <= 0.0 or time_interval_s > 3600.0:
        raise ValueError("time_interval_s must be > 0 and <= 3600 for hourly/subhourly calculations.")
    return float(time_interval_s)


def classify_initialization_strategy(calculation_period_type: str, initialization_cycle_repetitions: int) -> str:
    """
    Summary:
        Classify the starting-condition strategy for the ISO 52017-1 calculation scaffold.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.7.2
        Annex: None
        Equation/Table: Specification of starting conditions
        Audit ID: CL-52017-022
        Normative status: normative

    Mathematical form:
        annual_cycle -> annual_preceding_period_required; short_cycle -> short_cycle_repetition_used

    Parameters:
        calculation_period_type:
            Type: str
            Unit: dimensionless
            Meaning: Calculation period class.
            Valid range: annual_cycle or short_cycle.
            Source: user input or application standard
        initialization_cycle_repetitions:
            Type: int
            Unit: count
            Meaning: Number of short-cycle repetitions used before the actual calculation period.
            Valid range: >= 0 for annual_cycle and >= 1 for short_cycle.
            Source: user input or convergence procedure

    Returns:
        Type: str
        Unit: dimensionless
        Meaning: Explicit initialization-strategy classification.

    Assumptions:
        - The function classifies the setup; it does not prove that initial node influence is negligible.
        - Annual-cycle preceding-period data are not generated by this package.

    Sign convention:
        - No heat-flow sign convention is applied.

    Unit convention:
        - Repetition count is dimensionless.

    Applicability:
        - Use to make Clause 6.4.7.2 starting-condition handling auditable in runner outputs.

    Limitations:
        - Does not perform convergence analysis of repeated short cycles.

    Raises:
        ValueError: If period type is unsupported or repetition count is invalid.

    Examples:
        >>> classify_initialization_strategy('short_cycle', 2)
        'short_cycle_repetition_used'

    Tests:
        Unit tests:
            - tests/test_calculation_procedure.py::test_initialization_strategy_is_explicit
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if calculation_period_type not in ALLOWED_CALCULATION_PERIOD_TYPES:
        raise ValueError(f"Unsupported calculation_period_type: {calculation_period_type!r}.")
    if initialization_cycle_repetitions < 0:
        raise ValueError("initialization_cycle_repetitions must be non-negative.")
    if calculation_period_type == "short_cycle":
        if initialization_cycle_repetitions < 1:
            raise ValueError("short_cycle requires at least one explicit initialization repetition.")
        return "short_cycle_repetition_used"
    return "annual_preceding_period_required"


def classify_boundary_condition_status(boundary_condition_type: str) -> str:
    """
    Summary:
        Classify an ISO 52017-1 single-zone boundary-condition category for the scaffold.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.8
        Annex: None
        Equation/Table: Boundary-condition categories
        Audit ID: CL-52017-023
        Normative status: normative

    Mathematical form:
        boundary condition enum -> scaffold support status

    Parameters:
        boundary_condition_type:
            Type: str
            Unit: dimensionless
            Meaning: Boundary-condition category selected for the calculation case.
            Valid range: similar_zone, defined_adjacent_temperature, thermally_unconditioned_space, ground_iso13370, multi_zone_required.
            Source: user input or application standard

    Returns:
        Type: str
        Unit: dimensionless
        Meaning: supported_scaffold, external_reference_required or multi_zone_solver_required.

    Assumptions:
        - Similar-zone, defined-adjacent-temperature and thermally-unconditioned-space cases can be represented as scaffold categories.
        - Ground-coupled heat transfer requires ISO 13370 calculation data.
        - Multi-zone thermal coupling requires a solver outside this v0.6 single-zone scaffold.

    Sign convention:
        - No heat-flow sign convention is applied.

    Unit convention:
        - Boundary-condition categories are dimensionless strings.

    Applicability:
        - Use to prevent hidden treatment of ground or multi-zone cases.

    Limitations:
        - Does not calculate adjacent-zone or ground heat transfer.

    Raises:
        ValueError: If the boundary-condition category is unsupported.

    Examples:
        >>> classify_boundary_condition_status('ground_iso13370')
        'external_reference_required'

    Tests:
        Unit tests:
            - tests/test_calculation_procedure.py::test_boundary_condition_classification
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if boundary_condition_type not in ALLOWED_BOUNDARY_CONDITION_TYPES:
        raise ValueError(f"Unsupported boundary_condition_type: {boundary_condition_type!r}.")
    if boundary_condition_type == "ground_iso13370":
        return "external_reference_required"
    if boundary_condition_type == "multi_zone_required":
        return "multi_zone_solver_required"
    return "supported_scaffold"


def run_single_timestep_scaffold(time_step_input: ProcedureTimeStepInput, phase: str = "actual") -> ProcedureTimeStepResult:
    """
    Summary:
        Execute audited equation kernels for one ISO 52017-1 scaffolded time interval.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.1, 6.4.5.2.2, 6.4.5.8 and 6.4.7.3
        Annex: None
        Equation/Table: Formulae (1), (2), (13), (32), (33)
        Audit ID: EQ-52017-001; EQ-52017-002; EQ-52017-013; EQ-52017-032; EQ-52017-033; CL-52017-022
        Normative status: normative

    Mathematical form:
        one time-step input -> selected audited equation-kernel outputs

    Parameters:
        time_step_input:
            Type: ProcedureTimeStepInput
            Unit: dimensionless
            Meaning: Unit-explicit input data for one calculation interval.
            Valid range: Validated dataclass fields.
            Source: examples/minimal_case_example.json or user input
        phase:
            Type: str
            Unit: dimensionless
            Meaning: Calculation phase tag.
            Valid range: initialization or actual.
            Source: procedure scaffold

    Returns:
        Type: ProcedureTimeStepResult
        Unit: dimensionless
        Meaning: Selected time-step outputs computed by audited equation kernels.

    Assumptions:
        - Inputs are already prepared for the selected time interval.
        - This function does not solve the complete global temperature system or transient conduction model.

    Sign convention:
        - Heat flow to the relevant node follows the sign convention of the called equation kernels.

    Unit convention:
        - All units are explicit in dataclass field names.
        - No unit conversion is performed.

    Applicability:
        - Use as a transparent time-step-level scaffold for package integration and test plumbing.

    Limitations:
        - Not a full hourly/subhourly zone simulation and not a complete ISO 52016-1 application solver.

    Raises:
        ValueError: If phase is not initialization or actual, or if called kernels reject their inputs.

    Examples:
        >>> step = ProcedureTimeStepInput(0, 0.6, 20.0, [20.0, 24.0], [3.0, 1.0], 3.0, 22.0, 20.0, 1000.0, 1.2, 0.1, 15.0, 2466000.0, 0.008, 0.010)
        >>> run_single_timestep_scaffold(step).operative_temperature_c
        20.6

    Tests:
        Unit tests:
            - tests/test_calculation_procedure.py::test_single_timestep_scaffold_calls_equation_kernels
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if phase not in {"initialization", "actual"}:
        raise ValueError("phase must be 'initialization' or 'actual'.")
    mean_radiant_c = mean_radiant_temperature_c(time_step_input.surface_temperatures_c, time_step_input.surface_areas_m2)
    operative_c = operative_temperature_c(
        time_step_input.air_fraction,
        time_step_input.internal_air_temperature_c,
        mean_radiant_c,
    )
    convective_flux_w_m2 = surface_convective_flux_w_m2(
        time_step_input.convective_coefficient_w_m2k,
        time_step_input.surface_temperature_c,
        time_step_input.adjacent_air_temperature_c,
    )
    sensible_ventilation_w = sensible_ventilation_heat_flow_w(
        time_step_input.specific_heat_capacity_air_j_kgk,
        time_step_input.dry_air_density_kg_m3,
        time_step_input.volume_air_flow_rate_m3_s,
        time_step_input.supply_air_temperature_c,
        time_step_input.internal_air_temperature_c,
    )
    latent_ventilation_w = latent_ventilation_heat_flow_w(
        time_step_input.latent_heat_of_vaporization_j_kg,
        time_step_input.dry_air_density_kg_m3,
        time_step_input.volume_air_flow_rate_m3_s,
        time_step_input.supply_moisture_content_kg_kg,
        time_step_input.internal_moisture_content_kg_kg,
    )
    return ProcedureTimeStepResult(
        time_index=time_step_input.time_index,
        phase=phase,
        mean_radiant_temperature_c=mean_radiant_c,
        operative_temperature_c=operative_c,
        surface_convective_flux_w_m2=convective_flux_w_m2,
        sensible_ventilation_heat_flow_w=sensible_ventilation_w,
        latent_ventilation_heat_flow_w=latent_ventilation_w,
        procedure_notes=[
            "Selected outputs are calculated by audited equation kernels only.",
            "No hidden national choices, convergence criteria, or full transient node-state solver are applied.",
        ],
    )


def run_calculation_procedure_scaffold(config: ProcedureScaffoldConfig, time_steps: list[ProcedureTimeStepInput]) -> ProcedureScaffoldResult:
    """
    Summary:
        Run the v0.6 ISO 52017-1 generic calculation-procedure scaffold over explicit time-step inputs.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.7 and 6.4.8
        Annex: None
        Equation/Table: Calculation steps and single-zone boundary conditions
        Audit ID: CL-52017-022; CL-52017-023
        Normative status: normative

    Mathematical form:
        validate procedure config -> classify initialization/boundary conditions -> run audited time-step kernels

    Parameters:
        config:
            Type: ProcedureScaffoldConfig
            Unit: dimensionless
            Meaning: Procedure-level configuration and scope declarations.
            Valid range: Validated dataclass fields.
            Source: user input schema
        time_steps:
            Type: list[ProcedureTimeStepInput]
            Unit: dimensionless
            Meaning: Actual calculation-period time-step inputs.
            Valid range: Non-empty list of valid time-step inputs.
            Source: user input schema

    Returns:
        Type: ProcedureScaffoldResult
        Unit: dimensionless
        Meaning: Initialization and actual-period scaffold results plus explicit scope notes.

    Assumptions:
        - The scaffold exposes the generic sequence required by ISO 52017-1 but does not select an application-standard numerical technique.
        - Heating/cooling and humidification/dehumidification load solution modes are declared but not solved iteratively in v0.6.

    Sign convention:
        - Heat-flow signs are inherited from the called equation kernels.

    Unit convention:
        - Time interval is seconds and all physical inputs carry unit suffixes.
        - No unit conversion is performed.

    Applicability:
        - Use to integrate ISO 52017-1 equation kernels into a transparent procedure wrapper without creating a monolithic solver.

    Limitations:
        - Does not perform convergence checks, transient conduction discretization, global matrix assembly, ISO 13370 ground calculation, or multi-zone simultaneous solution.

    Raises:
        ValueError: If configuration or time-step input list is invalid.

    Examples:
        >>> cfg = ProcedureScaffoldConfig(3600.0, 'short_cycle', 1, 'defined_adjacent_temperature')
        >>> step = ProcedureTimeStepInput(0, 0.6, 20.0, [20.0, 24.0], [3.0, 1.0], 3.0, 22.0, 20.0, 1000.0, 1.2, 0.1, 15.0, 2466000.0, 0.008, 0.010)
        >>> run_calculation_procedure_scaffold(cfg, [step]).status
        'completed_calculation_procedure_scaffold'

    Tests:
        Unit tests:
            - tests/test_calculation_procedure.py::test_procedure_scaffold_separates_initialization_and_actual_results
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    validate_time_interval_s(config.time_interval_s)
    if not time_steps:
        raise ValueError("time_steps must not be empty.")
    initialization_strategy = classify_initialization_strategy(
        config.calculation_period_type,
        config.initialization_cycle_repetitions,
    )
    boundary_status = classify_boundary_condition_status(config.boundary_condition_type)

    initialization_results: list[dict[str, Any]] = []
    if config.calculation_period_type == "short_cycle":
        for _repeat_index in range(config.initialization_cycle_repetitions):
            for step in time_steps:
                initialization_results.append(asdict(run_single_timestep_scaffold(step, phase="initialization")))

    actual_results = [asdict(run_single_timestep_scaffold(step, phase="actual")) for step in time_steps]
    notes = [
        "The scaffold follows the ISO 52017-1 sequence of starting-condition classification followed by internal-condition calculation.",
        "The package does not infer that initialization has converged; convergence criteria remain application-specific.",
        f"Sensible load solution mode declared by user: {config.load_solution_mode}.",
        f"Moisture load solution mode declared by user: {config.moisture_solution_mode}.",
    ]
    if boundary_status == "external_reference_required":
        notes.append("Ground-coupled boundary conditions require ISO 13370 input/output and are not solved inside this scaffold.")
    if boundary_status == "multi_zone_solver_required":
        notes.append("Multi-zone thermal coupling requires a dedicated multi-zone solver outside this v0.6 scaffold.")

    return ProcedureScaffoldResult(
        status="completed_calculation_procedure_scaffold",
        initialization_strategy=initialization_strategy,
        boundary_condition_status=boundary_status,
        actual_time_step_results=actual_results,
        initialization_time_step_results=initialization_results,
        procedure_notes=notes,
    )
