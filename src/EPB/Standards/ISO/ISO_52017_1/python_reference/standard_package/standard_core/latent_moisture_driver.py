"""Latent moisture-load time-series driver and aggregation helpers for ISO 52017-1."""

from __future__ import annotations

from dataclasses import dataclass
from math import isfinite
from typing import Any, Sequence

from .balances import zone_moisture_balance_residual_kg_s
from .ventilation import LATENT_HEAT_OF_VAPORIZATION_WATER_J_KG, latent_ventilation_heat_flow_w


@dataclass(frozen=True)
class MoistureAirStorageInput:
    """
    Summary:
        Input data structure for the internal dry-air moisture storage term used in Formula (34).

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.6.1 and 6.4.7.3
        Table/Equation: Formula (34), internal-air moisture storage term
        Audit ID: EQ-52017-034; CL-52017-023

    Fields:
        dry_air_density_kg_m3:
            Type: float
            Unit: kg/m3
            Meaning: Density of dry air used in the moisture storage term.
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
            Meaning: Traceability note for the chosen storage data.
            Required: no
            Default: empty string
            Valid range: String.

    Validation:
        - Numeric fields shall be finite and strictly positive.
        - Additional hygroscopic storage in materials is not included unless represented explicitly as moisture_absorption_kg_s at each step.

    Used by:
        - standard_core.latent_moisture_driver.solve_moisture_load_for_setpoint_c
        - standard_core.latent_moisture_driver.run_latent_moisture_time_series_c
    """

    dry_air_density_kg_m3: float
    internal_air_volume_m3: float
    source_note: str = ""


@dataclass(frozen=True)
class LatentMoistureTimeStepInput:
    """
    Summary:
        Input data structure for one hourly/subhourly moisture-balance time step.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.8, 6.4.6.1, 6.4.6.2 and 6.4.7.3
        Table/Equation: Formulae (33) and (34)
        Audit ID: EQ-52017-033; EQ-52017-034; CL-52017-023

    Fields:
        time_index:
            Type: int
            Unit: count
            Meaning: Zero-based time-step index.
            Required: yes
            Default: none
            Valid range: >= 0
        timestamp:
            Type: str
            Unit: dimensionless
            Meaning: Optional user-facing timestamp label.
            Required: no
            Default: empty string
            Valid range: String.
        volume_air_flow_rate_m3_s:
            Type: float
            Unit: m3/s
            Meaning: Total volume air flow rate entering the zone.
            Required: yes
            Default: none
            Valid range: >= 0
        supply_moisture_content_kg_kg:
            Type: float
            Unit: kg/kg(dry air)
            Meaning: Moisture content of supply air.
            Required: yes
            Default: none
            Valid range: >= 0
        internal_moisture_production_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Internal moisture production in the zone.
            Required: yes
            Default: none
            Valid range: finite real number
        moisture_absorption_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Moisture absorption by materials, positive for removal from air and negative for desorption.
            Required: yes
            Default: none
            Valid range: finite real number
        control_mode:
            Type: str
            Unit: dimensionless
            Meaning: Moisture solution mode for the step.
            Required: yes
            Default: none
            Valid range: setpoint_moisture_content or prescribed_moisture_load
        target_internal_moisture_content_kg_kg:
            Type: float | None
            Unit: kg/kg(dry air)
            Meaning: Target internal moisture content for setpoint mode.
            Required: only for setpoint_moisture_content
            Default: None
            Valid range: >= 0 or None
        prescribed_moisture_load_kg_s:
            Type: float | None
            Unit: kg/s
            Meaning: Prescribed humidification/dehumidification moisture load for prescribed-load mode.
            Required: only for prescribed_moisture_load
            Default: None
            Valid range: finite real number or None
        previous_internal_moisture_content_kg_kg:
            Type: float | None
            Unit: kg/kg(dry air)
            Meaning: Explicit previous internal moisture content for explicit_per_step previous-state mode.
            Required: only for explicit_per_step mode
            Default: None
            Valid range: >= 0 or None
        role:
            Type: str
            Unit: dimensionless
            Meaning: Time-step role for warm-up separation.
            Required: no
            Default: actual
            Valid range: initialization or actual
        source_note:
            Type: str
            Unit: dimensionless
            Meaning: Traceability note for the step inputs.
            Required: no
            Default: empty string
            Valid range: String.

    Validation:
        - Absorption/desorption is an explicit input in every step, including explicit zero values.
        - Setpoint mode requires a non-negative target moisture content.
        - Prescribed-load mode requires a finite prescribed moisture load.

    Used by:
        - standard_core.latent_moisture_driver.run_latent_moisture_time_series_c
    """

    time_index: int
    timestamp: str
    volume_air_flow_rate_m3_s: float
    supply_moisture_content_kg_kg: float
    internal_moisture_production_kg_s: float
    moisture_absorption_kg_s: float
    control_mode: str
    target_internal_moisture_content_kg_kg: float | None = None
    prescribed_moisture_load_kg_s: float | None = None
    previous_internal_moisture_content_kg_kg: float | None = None
    role: str = "actual"
    source_note: str = ""


@dataclass(frozen=True)
class LatentMoistureTimeSeriesInput:
    """
    Summary:
        Input data structure for an hourly/subhourly moisture-balance time series.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.2, 6.4.6.1, 6.4.6.2, 6.4.7.2 and 6.4.7.3
        Table/Equation: Formulae (33), (34) and calculation-step separation
        Audit ID: EQ-52017-033; EQ-52017-034; CL-52017-018; CL-52017-022; CL-52017-023

    Fields:
        time_interval_s:
            Type: float
            Unit: s
            Meaning: Calculation interval length.
            Required: yes
            Default: none
            Valid range: 0 < value <= 3600
        storage_input:
            Type: MoistureAirStorageInput
            Unit: dimensionless
            Meaning: Dry-air density and zone-air volume for Formula (34) storage.
            Required: yes
            Default: none
            Valid range: valid MoistureAirStorageInput
        time_steps:
            Type: list[LatentMoistureTimeStepInput]
            Unit: dimensionless
            Meaning: Ordered moisture-balance steps including optional initialization steps.
            Required: yes
            Default: none
            Valid range: non-empty list
        initialization_step_count:
            Type: int
            Unit: count
            Meaning: Number of leading initialization steps when step roles are not explicitly set.
            Required: no
            Default: 0
            Valid range: 0 <= value <= len(time_steps)
        previous_state_mode:
            Type: str
            Unit: dimensionless
            Meaning: Previous-moisture handling mode.
            Required: yes
            Default: carry_forward_solution
            Valid range: carry_forward_solution or explicit_per_step
        initial_internal_moisture_content_kg_kg:
            Type: float | None
            Unit: kg/kg(dry air)
            Meaning: Initial internal moisture content for carry_forward_solution mode.
            Required: only for carry_forward_solution
            Default: None
            Valid range: >= 0 or None
        latent_heat_of_vaporization_j_kg:
            Type: float
            Unit: J/kg
            Meaning: Latent heat used to convert moisture load to latent heat flow.
            Required: no
            Default: 2466000.0
            Valid range: > 0
        source_note:
            Type: str
            Unit: dimensionless
            Meaning: Traceability note for the sequence configuration.
            Required: no
            Default: empty string
            Valid range: String.

    Validation:
        - The interval shall be hourly or subhourly.
        - Previous-state handling shall be explicit.
        - No material absorption/desorption model is inferred; each step provides moisture_absorption_kg_s.

    Used by:
        - standard_core.latent_moisture_driver.run_latent_moisture_time_series_c
        - standard_core.runner_support.run_case_file
    """

    time_interval_s: float
    storage_input: MoistureAirStorageInput
    time_steps: list[LatentMoistureTimeStepInput]
    initialization_step_count: int = 0
    previous_state_mode: str = "carry_forward_solution"
    initial_internal_moisture_content_kg_kg: float | None = None
    latent_heat_of_vaporization_j_kg: float = LATENT_HEAT_OF_VAPORIZATION_WATER_J_KG
    source_note: str = ""


@dataclass(frozen=True)
class LatentMoistureStepResult:
    """
    Summary:
        Result data structure for one Formula (33)/(34) moisture-balance step.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.8, 6.4.6.1, 6.4.6.2 and 7.1
        Table/Equation: Formulae (33), (34) and calculation report requirement
        Audit ID: EQ-52017-033; EQ-52017-034; CL-52017-026

    Fields:
        time_index:
            Type: int
            Unit: count
            Meaning: Time-step index copied from input.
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
            Meaning: initialization or actual.
            Required: yes
            Default: none
            Valid range: initialization or actual
        control_mode:
            Type: str
            Unit: dimensionless
            Meaning: Moisture solution mode used for this step.
            Required: yes
            Default: none
            Valid range: setpoint_moisture_content or prescribed_moisture_load
        previous_internal_moisture_content_kg_kg:
            Type: float
            Unit: kg/kg(dry air)
            Meaning: Previous internal moisture content used in the backward-Euler storage term.
            Required: yes
            Default: none
            Valid range: >= 0
        calculated_internal_moisture_content_kg_kg:
            Type: float
            Unit: kg/kg(dry air)
            Meaning: Solved or target internal moisture content for the current step.
            Required: yes
            Default: none
            Valid range: >= 0
        humidification_dehumidification_load_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Moisture load; positive humidification, negative dehumidification.
            Required: yes
            Default: none
            Valid range: finite real number
        latent_load_w:
            Type: float
            Unit: W
            Meaning: Latent heat-flow equivalent of the moisture load.
            Required: yes
            Default: none
            Valid range: finite real number
        ventilation_latent_heat_flow_w:
            Type: float
            Unit: W
            Meaning: Latent ventilation heat flow calculated by Formula (33).
            Required: yes
            Default: none
            Valid range: finite real number
        moisture_balance_residual_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Formula (34) residual after solving.
            Required: yes
            Default: none
            Valid range: near zero for balanced steps
        moisture_load_status:
            Type: str
            Unit: dimensionless
            Meaning: Sign classification of the moisture load.
            Required: yes
            Default: none
            Valid range: humidification, dehumidification or neutral
        notes:
            Type: list[str]
            Unit: dimensionless
            Meaning: Audit notes for the step.
            Required: yes
            Default: none
            Valid range: list of strings

    Validation:
        - The residual shall be finite and close to zero in normal use.
        - Positive load means humidification supply; negative load means dehumidification removal.

    Used by:
        - standard_core.latent_moisture_driver.latent_moisture_step_result_to_dict
        - standard_core.latent_moisture_driver.run_latent_moisture_time_series_c
    """

    time_index: int
    timestamp: str
    role: str
    control_mode: str
    previous_internal_moisture_content_kg_kg: float
    calculated_internal_moisture_content_kg_kg: float
    humidification_dehumidification_load_kg_s: float
    latent_load_w: float
    ventilation_latent_heat_flow_w: float
    moisture_balance_residual_kg_s: float
    moisture_load_status: str
    notes: list[str]


@dataclass(frozen=True)
class LatentMoistureTimeSeriesResult:
    """
    Summary:
        Result data structure for an hourly/subhourly latent-moisture time-series run.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.2, 6.4.6.1, 6.4.6.2, 6.4.7.2, 6.4.7.3 and 7.1
        Table/Equation: Formulae (33), (34), calculation-step separation and report requirement
        Audit ID: EQ-52017-033; EQ-52017-034; CL-52017-018; CL-52017-022; CL-52017-023; CL-52017-026

    Fields:
        status:
            Type: str
            Unit: dimensionless
            Meaning: Execution status.
            Required: yes
            Default: none
            Valid range: completed_latent_moisture_time_series
        time_interval_s:
            Type: float
            Unit: s
            Meaning: Calculation interval used by all steps.
            Required: yes
            Default: none
            Valid range: 0 < value <= 3600
        previous_state_mode:
            Type: str
            Unit: dimensionless
            Meaning: Previous-moisture state mode used by the driver.
            Required: yes
            Default: none
            Valid range: carry_forward_solution or explicit_per_step
        latent_heat_of_vaporization_j_kg:
            Type: float
            Unit: J/kg
            Meaning: Latent heat used to convert moisture flow to heat flow.
            Required: yes
            Default: none
            Valid range: > 0
        initialization_step_results:
            Type: list[LatentMoistureStepResult]
            Unit: dimensionless
            Meaning: Warm-up/initialization results.
            Required: yes
            Default: none
            Valid range: list
        actual_time_step_results:
            Type: list[LatentMoistureStepResult]
            Unit: dimensionless
            Meaning: Actual-period results.
            Required: yes
            Default: none
            Valid range: list
        notes:
            Type: list[str]
            Unit: dimensionless
            Meaning: Audit notes for the sequence.
            Required: yes
            Default: none
            Valid range: list of strings

    Validation:
        - Initialization and actual-period results are separated explicitly.
        - The result reports the latent heat constant used in all conversions.

    Used by:
        - standard_core.latent_moisture_driver.latent_moisture_time_series_result_to_dict
        - standard_core.runner_support.run_case_file
    """

    status: str
    time_interval_s: float
    previous_state_mode: str
    latent_heat_of_vaporization_j_kg: float
    initialization_step_results: list[LatentMoistureStepResult]
    actual_time_step_results: list[LatentMoistureStepResult]
    notes: list[str]


@dataclass(frozen=True)
class MoistureLoadAggregationResult:
    """
    Summary:
        Aggregated mass and latent-energy result for a constant-interval moisture-load sequence.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 5.1, 6.1, 6.2, 6.4.6.2 and 7.1
        Table/Equation: Table 2 humidification/dehumidification load output and latent-energy relation
        Audit ID: TB-52017-004; EQ-52017-034; CL-52017-026

    Fields:
        status:
            Type: str
            Unit: dimensionless
            Meaning: Aggregation status.
            Required: yes
            Default: none
            Valid range: completed_moisture_load_aggregation
        time_interval_s:
            Type: float
            Unit: s
            Meaning: Constant time interval.
            Required: yes
            Default: none
            Valid range: 0 < value <= 3600
        step_count:
            Type: int
            Unit: count
            Meaning: Number of samples included.
            Required: yes
            Default: none
            Valid range: >= 0
        signed_moisture_mass_kg:
            Type: float
            Unit: kg
            Meaning: Algebraic moisture-load integral.
            Required: yes
            Default: none
            Valid range: finite real number
        humidification_mass_kg:
            Type: float
            Unit: kg
            Meaning: Integrated positive moisture-load mass.
            Required: yes
            Default: none
            Valid range: >= 0
        dehumidification_mass_kg:
            Type: float
            Unit: kg
            Meaning: Integrated magnitude of negative moisture-load mass.
            Required: yes
            Default: none
            Valid range: >= 0
        signed_latent_energy_kwh:
            Type: float
            Unit: kWh
            Meaning: Algebraic latent-energy equivalent of signed_moisture_mass_kg.
            Required: yes
            Default: none
            Valid range: finite real number
        humidification_latent_energy_kwh:
            Type: float
            Unit: kWh
            Meaning: Latent-energy equivalent of positive humidification mass.
            Required: yes
            Default: none
            Valid range: >= 0
        dehumidification_latent_energy_kwh:
            Type: float
            Unit: kWh
            Meaning: Latent-energy magnitude equivalent of negative dehumidification mass.
            Required: yes
            Default: none
            Valid range: >= 0
        peak_humidification_load_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Largest positive moisture load.
            Required: yes
            Default: none
            Valid range: >= 0
        peak_dehumidification_load_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Most negative moisture load.
            Required: yes
            Default: none
            Valid range: <= 0
        mean_moisture_load_kg_s:
            Type: float | None
            Unit: kg/s
            Meaning: Arithmetic mean of the moisture-load sequence.
            Required: yes
            Default: none
            Valid range: finite real number or None
        notes:
            Type: list[str]
            Unit: dimensionless
            Meaning: Audit notes for unit conversion and sign convention.
            Required: yes
            Default: none
            Valid range: list of strings

    Validation:
        - All moisture loads shall be finite.
        - Energies are converted through the explicitly reported latent heat of vaporization.

    Used by:
        - standard_core.latent_moisture_driver.aggregate_moisture_loads_c
        - standard_core.latent_moisture_driver.aggregate_latent_moisture_time_series_c
    """

    status: str
    time_interval_s: float
    step_count: int
    signed_moisture_mass_kg: float
    humidification_mass_kg: float
    dehumidification_mass_kg: float
    signed_latent_energy_kwh: float
    humidification_latent_energy_kwh: float
    dehumidification_latent_energy_kwh: float
    peak_humidification_load_kg_s: float
    peak_dehumidification_load_kg_s: float
    mean_moisture_load_kg_s: float | None
    notes: list[str]


@dataclass(frozen=True)
class LatentMoistureAggregationResult:
    """
    Summary:
        Aggregated result for a latent-moisture time series with initialization separation.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 5.1, 6.1, 6.2, 6.4.6.2, 6.4.7.2, 6.4.7.3 and 7.1
        Table/Equation: Table 2 load outputs and calculation report requirement
        Audit ID: TB-52017-004; EQ-52017-034; CL-52017-022; CL-52017-023; CL-52017-026

    Fields:
        status:
            Type: str
            Unit: dimensionless
            Meaning: Aggregation status.
            Required: yes
            Default: none
            Valid range: completed_latent_moisture_aggregation
        include_initialization_in_totals:
            Type: bool
            Unit: dimensionless
            Meaning: Whether warm-up steps are included in reported totals.
            Required: yes
            Default: none
            Valid range: True or False
        initialization_step_count:
            Type: int
            Unit: count
            Meaning: Number of initialization steps.
            Required: yes
            Default: none
            Valid range: >= 0
        actual_step_count:
            Type: int
            Unit: count
            Meaning: Number of actual-period steps.
            Required: yes
            Default: none
            Valid range: >= 0
        actual_period:
            Type: MoistureLoadAggregationResult
            Unit: dimensionless
            Meaning: Aggregation over actual-period steps only.
            Required: yes
            Default: none
            Valid range: valid MoistureLoadAggregationResult
        reported_totals:
            Type: MoistureLoadAggregationResult
            Unit: dimensionless
            Meaning: Aggregation over the reported totals interval.
            Required: yes
            Default: none
            Valid range: valid MoistureLoadAggregationResult
        initialization_period:
            Type: MoistureLoadAggregationResult
            Unit: dimensionless
            Meaning: Aggregation over initialization/warm-up steps only.
            Required: yes
            Default: none
            Valid range: valid MoistureLoadAggregationResult
        ventilation_latent_heat_actual_kwh:
            Type: float
            Unit: kWh
            Meaning: Algebraic integral of Formula (33) ventilation latent heat flow over actual steps.
            Required: yes
            Default: none
            Valid range: finite real number
        notes:
            Type: list[str]
            Unit: dimensionless
            Meaning: Audit notes for aggregation and limitations.
            Required: yes
            Default: none
            Valid range: list of strings

    Validation:
        - Source time-series result shall be completed.
        - Initialization exclusion shall be visible in the returned structure.

    Used by:
        - standard_core.latent_moisture_driver.aggregate_latent_moisture_time_series_c
        - standard_core.latent_moisture_driver.latent_moisture_aggregation_result_to_dict
    """

    status: str
    include_initialization_in_totals: bool
    initialization_step_count: int
    actual_step_count: int
    actual_period: MoistureLoadAggregationResult
    reported_totals: MoistureLoadAggregationResult
    initialization_period: MoistureLoadAggregationResult
    ventilation_latent_heat_actual_kwh: float
    notes: list[str]


def solve_moisture_load_for_setpoint_c(storage_input: MoistureAirStorageInput, time_interval_s: float, previous_internal_moisture_content_kg_kg: float, target_internal_moisture_content_kg_kg: float, volume_air_flow_rate_m3_s: float, supply_moisture_content_kg_kg: float, internal_moisture_production_kg_s: float, moisture_absorption_kg_s: float) -> float:
    """
    Summary:
        Calculate the humidification/dehumidification moisture load required to hold a target internal moisture content.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.6.1 and 6.4.6.2
        Annex: None
        Equation/Table: Formula (34)
        Audit ID: EQ-52017-034
        Normative status: normative equation with explicit backward-Euler package discretization

    Mathematical form:
        G_ld = rho*V*(x_t - x_prev)/dt - rho*qV*(x_sup - x_t) - G_int + G_abs.

    Parameters:
        storage_input:
            Type: MoistureAirStorageInput
            Unit: dimensionless
            Meaning: Dry-air density and zone-air volume used for moisture storage.
            Valid range: valid storage input.
            Source: user input or application standard
        time_interval_s:
            Type: float
            Unit: s
            Meaning: Calculation interval.
            Valid range: 0 < value <= 3600.
            Source: user input
        previous_internal_moisture_content_kg_kg:
            Type: float
            Unit: kg/kg(dry air)
            Meaning: Previous internal air moisture content.
            Valid range: >= 0.
            Source: previous state
        target_internal_moisture_content_kg_kg:
            Type: float
            Unit: kg/kg(dry air)
            Meaning: Target current internal air moisture content.
            Valid range: >= 0.
            Source: setpoint input
        volume_air_flow_rate_m3_s:
            Type: float
            Unit: m3/s
            Meaning: Entering ventilation air flow rate.
            Valid range: >= 0.
            Source: ventilation input
        supply_moisture_content_kg_kg:
            Type: float
            Unit: kg/kg(dry air)
            Meaning: Supply air moisture content.
            Valid range: >= 0.
            Source: boundary input
        internal_moisture_production_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Internal moisture production.
            Valid range: finite real number.
            Source: internal gains/moisture input
        moisture_absorption_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Moisture absorption, positive for removal from zone air and negative for desorption.
            Valid range: finite real number.
            Source: explicit input; not calculated by this package

    Returns:
        Type: float
        Unit: kg/s
        Meaning: Required humidification/dehumidification load; positive humidification, negative dehumidification.

    Assumptions:
        - The time derivative in Formula (34) is approximated by backward Euler.
        - Absorption/desorption is an explicit input term.

    Sign convention:
        - Positive return value supplies moisture to the zone; negative return value removes moisture from the zone.

    Unit convention:
        - Moisture content is kg/kg(dry air); airflow is m3/s; time is seconds.

    Applicability:
        - Applicable to one thermal zone and one hourly/subhourly interval with known previous moisture content.

    Limitations:
        - Does not calculate relative humidity, vapour pressure, hygroscopic buffering, or equipment performance.

    Raises:
        ValueError: If numerical inputs are non-finite or outside their valid ranges.

    Examples:
        >>> s = MoistureAirStorageInput(1.2, 100.0)
        >>> round(solve_moisture_load_for_setpoint_c(s, 3600.0, 0.010, 0.010, 0.1, 0.008, 0.00001, 0.0), 8)
        0.00023

    Tests:
        Unit tests:
            - tests/test_latent_moisture_time_series_driver.py::test_setpoint_moisture_load_balances_formula_34
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _validate_storage_input(storage_input)
    _validate_common_moisture_terms(time_interval_s, previous_internal_moisture_content_kg_kg, volume_air_flow_rate_m3_s, supply_moisture_content_kg_kg)
    if not _finite(target_internal_moisture_content_kg_kg) or target_internal_moisture_content_kg_kg < 0.0:
        raise ValueError("target_internal_moisture_content_kg_kg must be finite and non-negative.")
    if not _finite(internal_moisture_production_kg_s) or not _finite(moisture_absorption_kg_s):
        raise ValueError("internal_moisture_production_kg_s and moisture_absorption_kg_s must be finite.")
    rho = storage_input.dry_air_density_kg_m3
    storage_kg_s = rho * storage_input.internal_air_volume_m3 * (target_internal_moisture_content_kg_kg - previous_internal_moisture_content_kg_kg) / time_interval_s
    ventilation_kg_s = rho * volume_air_flow_rate_m3_s * (supply_moisture_content_kg_kg - target_internal_moisture_content_kg_kg)
    return storage_kg_s - ventilation_kg_s - internal_moisture_production_kg_s + moisture_absorption_kg_s


def solve_internal_moisture_content_from_prescribed_load_c(storage_input: MoistureAirStorageInput, time_interval_s: float, previous_internal_moisture_content_kg_kg: float, volume_air_flow_rate_m3_s: float, supply_moisture_content_kg_kg: float, internal_moisture_production_kg_s: float, moisture_absorption_kg_s: float, prescribed_moisture_load_kg_s: float) -> float:
    """
    Summary:
        Calculate current internal moisture content from Formula (34) with a prescribed moisture load.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.6.1 and 6.4.7.3
        Annex: None
        Equation/Table: Formula (34)
        Audit ID: EQ-52017-034
        Normative status: normative equation with explicit backward-Euler package discretization

    Mathematical form:
        x_t = (rho*qV*x_sup + G_int - G_abs + G_ld + rho*V*x_prev/dt) / (rho*qV + rho*V/dt).

    Parameters:
        storage_input:
            Type: MoistureAirStorageInput
            Unit: dimensionless
            Meaning: Dry-air density and zone-air volume.
            Valid range: valid storage input.
            Source: user input
        time_interval_s:
            Type: float
            Unit: s
            Meaning: Calculation interval.
            Valid range: 0 < value <= 3600.
            Source: user input
        previous_internal_moisture_content_kg_kg:
            Type: float
            Unit: kg/kg(dry air)
            Meaning: Previous internal moisture content.
            Valid range: >= 0.
            Source: previous state
        volume_air_flow_rate_m3_s:
            Type: float
            Unit: m3/s
            Meaning: Entering ventilation air flow rate.
            Valid range: >= 0.
            Source: ventilation input
        supply_moisture_content_kg_kg:
            Type: float
            Unit: kg/kg(dry air)
            Meaning: Supply air moisture content.
            Valid range: >= 0.
            Source: boundary input
        internal_moisture_production_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Internal moisture production.
            Valid range: finite real number.
            Source: internal moisture input
        moisture_absorption_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Absorption positive, desorption negative.
            Valid range: finite real number.
            Source: explicit input
        prescribed_moisture_load_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Prescribed humidification/dehumidification moisture load.
            Valid range: finite real number.
            Source: system/control input

    Returns:
        Type: float
        Unit: kg/kg(dry air)
        Meaning: Current internal moisture content satisfying the discretized balance.

    Assumptions:
        - Formula (34) is discretized by backward Euler over one interval.
        - Absorption/desorption is supplied explicitly.

    Sign convention:
        - Positive prescribed load supplies moisture; negative removes moisture.

    Unit convention:
        - Moisture content is kg/kg(dry air); time is seconds.

    Applicability:
        - Applicable when the humidification/dehumidification moisture load is given as input.

    Limitations:
        - Does not constrain the solved moisture content to comfort or saturation limits.

    Raises:
        ValueError: If numerical inputs are invalid or the solved moisture content is negative.

    Examples:
        >>> s = MoistureAirStorageInput(1.2, 100.0)
        >>> solve_internal_moisture_content_from_prescribed_load_c(s, 3600.0, 0.010, 0.0, 0.008, 0.0, 0.0, 0.0)
        0.01

    Tests:
        Unit tests:
            - tests/test_latent_moisture_time_series_driver.py::test_prescribed_load_solves_current_moisture_content
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _validate_storage_input(storage_input)
    _validate_common_moisture_terms(time_interval_s, previous_internal_moisture_content_kg_kg, volume_air_flow_rate_m3_s, supply_moisture_content_kg_kg)
    if not _finite(internal_moisture_production_kg_s) or not _finite(moisture_absorption_kg_s) or not _finite(prescribed_moisture_load_kg_s):
        raise ValueError("internal production, absorption and prescribed moisture load must be finite.")
    rho = storage_input.dry_air_density_kg_m3
    denominator = rho * volume_air_flow_rate_m3_s + rho * storage_input.internal_air_volume_m3 / time_interval_s
    if denominator <= 0.0:
        raise ValueError("Discretized moisture balance denominator must be positive.")
    numerator = (
        rho * volume_air_flow_rate_m3_s * supply_moisture_content_kg_kg
        + internal_moisture_production_kg_s
        - moisture_absorption_kg_s
        + prescribed_moisture_load_kg_s
        + rho * storage_input.internal_air_volume_m3 * previous_internal_moisture_content_kg_kg / time_interval_s
    )
    result = numerator / denominator
    if result < 0.0 or not _finite(result):
        raise ValueError("Solved internal moisture content is non-finite or negative.")
    return result


def latent_load_from_moisture_load_w(humidification_dehumidification_load_kg_s: float, latent_heat_of_vaporization_j_kg: float = LATENT_HEAT_OF_VAPORIZATION_WATER_J_KG) -> float:
    """
    Summary:
        Convert humidification/dehumidification moisture load to latent heat-flow load.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.6.2
        Annex: None
        Equation/Table: Latent load relation to Formula (34) moisture load
        Audit ID: EQ-52017-034
        Normative status: normative relation described in text

    Mathematical form:
        Phi_HU_DHU_ld = h_we * G_DHU_ld.

    Parameters:
        humidification_dehumidification_load_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Moisture load from Formula (34), positive supply and negative removal.
            Valid range: finite real number.
            Source: setpoint solver or prescribed input
        latent_heat_of_vaporization_j_kg:
            Type: float
            Unit: J/kg
            Meaning: Latent heat of vaporization.
            Valid range: > 0.
            Source: ISO 52017-1 Formula (33) constant or explicit input

    Returns:
        Type: float
        Unit: W
        Meaning: Latent heat-flow equivalent of the moisture load.

    Assumptions:
        - The same latent heat value is used for humidification and dehumidification reporting.

    Sign convention:
        - Positive heat flow corresponds to humidification; negative corresponds to dehumidification.

    Unit convention:
        - kg/s multiplied by J/kg gives W.

    Applicability:
        - Applicable to Formula (34) moisture-load reporting and aggregation.

    Limitations:
        - Does not include equipment efficiency, heat recovery or system distribution losses.

    Raises:
        ValueError: If inputs are non-finite or latent heat is not positive.

    Examples:
        >>> latent_load_from_moisture_load_w(0.001, 2466000.0)
        2466.0

    Tests:
        Unit tests:
            - tests/test_latent_moisture_time_series_driver.py::test_latent_load_sign_convention
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not _finite(humidification_dehumidification_load_kg_s):
        raise ValueError("humidification_dehumidification_load_kg_s must be finite.")
    if not _finite(latent_heat_of_vaporization_j_kg) or latent_heat_of_vaporization_j_kg <= 0.0:
        raise ValueError("latent_heat_of_vaporization_j_kg must be finite and greater than zero.")
    return humidification_dehumidification_load_kg_s * latent_heat_of_vaporization_j_kg


def run_latent_moisture_time_series_c(time_series_input: LatentMoistureTimeSeriesInput) -> LatentMoistureTimeSeriesResult:
    """
    Summary:
        Run a Formula (33)/(34) latent-moisture calculation over an hourly/subhourly time series.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.2, 6.4.5.8, 6.4.6.1, 6.4.6.2, 6.4.7.2, 6.4.7.3 and 7.1
        Annex: None
        Equation/Table: Formulae (33), (34), calculation steps and report requirement
        Audit ID: EQ-52017-033; EQ-52017-034; CL-52017-018; CL-52017-022; CL-52017-023; CL-52017-026
        Normative status: normative equation support with explicit package time-discretization choice

    Mathematical form:
        For each step, solve Formula (34) either for G_ld at a moisture setpoint or for x_int,a with prescribed G_ld; calculate Formula (33) ventilation latent heat flow and latent load h_we*G_ld.

    Parameters:
        time_series_input:
            Type: LatentMoistureTimeSeriesInput
            Unit: dimensionless
            Meaning: Time-series configuration and ordered moisture-balance steps.
            Valid range: valid time-series input.
            Source: user input or application-specific preprocessor

    Returns:
        Type: LatentMoistureTimeSeriesResult
        Unit: dimensionless
        Meaning: Initialization and actual-period moisture-balance results.

    Assumptions:
        - Formula (34) storage is discretized with backward Euler.
        - Absorption/desorption is explicit per time step and is not inferred from material data.

    Sign convention:
        - Positive moisture load is humidification supply; negative moisture load is dehumidification removal.

    Unit convention:
        - Moisture flow is kg/s, latent heat flow is W, and time interval is seconds.

    Applicability:
        - Applicable to auditable hourly/subhourly latent-moisture demonstrations for a single building thermal zone.

    Limitations:
        - Does not calculate relative humidity, saturation constraints, hygroscopic material buffering, HVAC equipment performance, or multi-zone moisture transfer.

    Raises:
        ValueError: If the sequence configuration or any step inputs are invalid.

    Examples:
        >>> storage = MoistureAirStorageInput(1.2, 100.0)
        >>> step = LatentMoistureTimeStepInput(0, 'h0', 0.1, 0.008, 0.00001, 0.0, 'setpoint_moisture_content', target_internal_moisture_content_kg_kg=0.010)
        >>> result = run_latent_moisture_time_series_c(LatentMoistureTimeSeriesInput(3600.0, storage, [step], initial_internal_moisture_content_kg_kg=0.010))
        >>> len(result.actual_time_step_results)
        1

    Tests:
        Unit tests:
            - tests/test_latent_moisture_time_series_driver.py::test_time_series_driver_separates_initialization_and_actual_steps
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _validate_time_series_input(time_series_input)
    carried_previous = time_series_input.initial_internal_moisture_content_kg_kg
    initialization_results: list[LatentMoistureStepResult] = []
    actual_results: list[LatentMoistureStepResult] = []
    for position, step in enumerate(time_series_input.time_steps):
        _validate_step_input(step)
        role = _resolve_step_role(step, position, time_series_input.initialization_step_count)
        previous = _resolve_previous_moisture_content(time_series_input, step, carried_previous)
        if step.control_mode == "setpoint_moisture_content":
            assert step.target_internal_moisture_content_kg_kg is not None
            current = float(step.target_internal_moisture_content_kg_kg)
            moisture_load = solve_moisture_load_for_setpoint_c(
                time_series_input.storage_input,
                time_series_input.time_interval_s,
                previous,
                current,
                step.volume_air_flow_rate_m3_s,
                step.supply_moisture_content_kg_kg,
                step.internal_moisture_production_kg_s,
                step.moisture_absorption_kg_s,
            )
        else:
            assert step.prescribed_moisture_load_kg_s is not None
            moisture_load = float(step.prescribed_moisture_load_kg_s)
            current = solve_internal_moisture_content_from_prescribed_load_c(
                time_series_input.storage_input,
                time_series_input.time_interval_s,
                previous,
                step.volume_air_flow_rate_m3_s,
                step.supply_moisture_content_kg_kg,
                step.internal_moisture_production_kg_s,
                step.moisture_absorption_kg_s,
                moisture_load,
            )
        derivative = (current - previous) / time_series_input.time_interval_s
        residual = zone_moisture_balance_residual_kg_s(
            time_series_input.storage_input.dry_air_density_kg_m3,
            step.volume_air_flow_rate_m3_s,
            step.supply_moisture_content_kg_kg,
            current,
            step.internal_moisture_production_kg_s,
            step.moisture_absorption_kg_s,
            moisture_load,
            time_series_input.storage_input.internal_air_volume_m3,
            derivative,
        )
        latent_load = latent_load_from_moisture_load_w(moisture_load, time_series_input.latent_heat_of_vaporization_j_kg)
        ventilation_latent = latent_ventilation_heat_flow_w(
            time_series_input.latent_heat_of_vaporization_j_kg,
            time_series_input.storage_input.dry_air_density_kg_m3,
            step.volume_air_flow_rate_m3_s,
            step.supply_moisture_content_kg_kg,
            current,
        )
        result = LatentMoistureStepResult(
            time_index=step.time_index,
            timestamp=step.timestamp,
            role=role,
            control_mode=step.control_mode,
            previous_internal_moisture_content_kg_kg=previous,
            calculated_internal_moisture_content_kg_kg=current,
            humidification_dehumidification_load_kg_s=moisture_load,
            latent_load_w=latent_load,
            ventilation_latent_heat_flow_w=ventilation_latent,
            moisture_balance_residual_kg_s=residual,
            moisture_load_status=_moisture_load_status(moisture_load),
            notes=[
                step.source_note or "Moisture-balance step executed with explicit inputs.",
                "Absorption/desorption was supplied explicitly; no material buffering model was inferred.",
            ],
        )
        if not _finite(result.moisture_balance_residual_kg_s):
            raise ValueError("Moisture balance residual is non-finite.")
        if role == "initialization":
            initialization_results.append(result)
        else:
            actual_results.append(result)
        if time_series_input.previous_state_mode == "carry_forward_solution":
            carried_previous = current
    return LatentMoistureTimeSeriesResult(
        status="completed_latent_moisture_time_series",
        time_interval_s=float(time_series_input.time_interval_s),
        previous_state_mode=time_series_input.previous_state_mode,
        latent_heat_of_vaporization_j_kg=float(time_series_input.latent_heat_of_vaporization_j_kg),
        initialization_step_results=initialization_results,
        actual_time_step_results=actual_results,
        notes=[
            "Formula (34) moisture storage uses a documented backward-Euler package discretization.",
            "Initialization/warm-up steps are reported separately from actual-period steps.",
            "Absorption/desorption remains explicit input or external-reference-required; it is not generated internally.",
        ],
    )


def aggregate_moisture_loads_c(moisture_loads_kg_s: Sequence[float], time_interval_s: float, latent_heat_of_vaporization_j_kg: float = LATENT_HEAT_OF_VAPORIZATION_WATER_J_KG) -> MoistureLoadAggregationResult:
    """
    Summary:
        Integrate a constant-interval moisture-load sequence and convert it to latent-energy equivalents.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 5.1, 6.1, 6.2, 6.4.6.2 and 7.1
        Annex: None
        Equation/Table: Table 2 humidification/dehumidification load output and latent load relation
        Audit ID: TB-52017-004; EQ-52017-034; CL-52017-026
        Normative status: normative output/report support with explicit package aggregation

    Mathematical form:
        m_signed = sum(G_i)*dt; E_signed_kWh = m_signed*h_we/3.6e6.

    Parameters:
        moisture_loads_kg_s:
            Type: Sequence[float]
            Unit: kg/s
            Meaning: Moisture-load samples, positive humidification and negative dehumidification.
            Valid range: finite real numbers.
            Source: Formula (34) time-series results
        time_interval_s:
            Type: float
            Unit: s
            Meaning: Constant calculation interval.
            Valid range: 0 < value <= 3600.
            Source: time-series configuration
        latent_heat_of_vaporization_j_kg:
            Type: float
            Unit: J/kg
            Meaning: Latent heat used for energy conversion.
            Valid range: > 0.
            Source: standard constant or explicit input

    Returns:
        Type: MoistureLoadAggregationResult
        Unit: dimensionless
        Meaning: Integrated mass, latent energy and peak moisture-load statistics.

    Assumptions:
        - Every moisture-load sample is the mean load over one constant interval.
        - Humidification and dehumidification totals are reported as non-negative magnitudes.

    Sign convention:
        - Positive moisture load is humidification supply; negative moisture load is dehumidification removal.

    Unit convention:
        - kg/s integrated over seconds gives kg; latent energy is reported in kWh.

    Applicability:
        - Applicable to Formula (34) output time series from this package.

    Limitations:
        - Does not group by calendar period, zone, system or occupancy state.

    Raises:
        ValueError: If time interval, latent heat, or any moisture load is invalid.

    Examples:
        >>> r = aggregate_moisture_loads_c([0.001, -0.0005], 3600.0, 2466000.0)
        >>> round(r.humidification_mass_kg, 3)
        3.6

    Tests:
        Unit tests:
            - tests/test_latent_moisture_time_series_driver.py::test_moisture_load_aggregation_splits_humidification_and_dehumidification
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not _finite(time_interval_s) or time_interval_s <= 0.0 or time_interval_s > 3600.0:
        raise ValueError("time_interval_s must be finite and within hourly/subhourly range 0 < dt <= 3600 s.")
    if not _finite(latent_heat_of_vaporization_j_kg) or latent_heat_of_vaporization_j_kg <= 0.0:
        raise ValueError("latent_heat_of_vaporization_j_kg must be finite and > 0.")
    loads = [float(v) for v in moisture_loads_kg_s]
    if any(not _finite(v) for v in loads):
        raise ValueError("moisture_loads_kg_s must contain finite values only.")
    humidification_mass = sum(max(v, 0.0) for v in loads) * time_interval_s
    dehumidification_mass = sum(max(-v, 0.0) for v in loads) * time_interval_s
    signed_mass = sum(loads) * time_interval_s
    conversion = latent_heat_of_vaporization_j_kg / 3_600_000.0
    return MoistureLoadAggregationResult(
        status="completed_moisture_load_aggregation",
        time_interval_s=float(time_interval_s),
        step_count=len(loads),
        signed_moisture_mass_kg=signed_mass,
        humidification_mass_kg=humidification_mass,
        dehumidification_mass_kg=dehumidification_mass,
        signed_latent_energy_kwh=signed_mass * conversion,
        humidification_latent_energy_kwh=humidification_mass * conversion,
        dehumidification_latent_energy_kwh=dehumidification_mass * conversion,
        peak_humidification_load_kg_s=max([0.0] + loads),
        peak_dehumidification_load_kg_s=min([0.0] + loads),
        mean_moisture_load_kg_s=(sum(loads) / len(loads) if loads else None),
        notes=[
            "Moisture loads are integrated over a constant explicit time interval.",
            "Humidification and dehumidification are split by sign and reported as mass/energy magnitudes.",
        ],
    )


def aggregate_latent_moisture_time_series_c(time_series_result: LatentMoistureTimeSeriesResult, include_initialization_in_totals: bool = False) -> LatentMoistureAggregationResult:
    """
    Summary:
        Aggregate a latent-moisture time-series result into actual-period, initialization-period and reported totals.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 5.1, 6.1, 6.2, 6.4.6.2, 6.4.7.2, 6.4.7.3 and 7.1
        Annex: None
        Equation/Table: Table 2 load outputs and calculation report requirement
        Audit ID: TB-52017-004; EQ-52017-034; CL-52017-022; CL-52017-023; CL-52017-026
        Normative status: normative output/report support with explicit package aggregation

    Mathematical form:
        actual = aggregate(actual G_ld); initialization = aggregate(initialization G_ld); reported totals include initialization only if requested.

    Parameters:
        time_series_result:
            Type: LatentMoistureTimeSeriesResult
            Unit: dimensionless
            Meaning: Completed latent-moisture time-series result.
            Valid range: status completed_latent_moisture_time_series.
            Source: standard_core.latent_moisture_driver.run_latent_moisture_time_series_c
        include_initialization_in_totals:
            Type: bool
            Unit: dimensionless
            Meaning: Whether warm-up loads are included in reported totals.
            Valid range: True or False.
            Source: explicit input configuration

    Returns:
        Type: LatentMoistureAggregationResult
        Unit: dimensionless
        Meaning: Aggregated moisture-load mass and latent-energy results.

    Assumptions:
        - All steps use the same constant time interval and latent heat of vaporization.
        - Initialization is excluded from reported totals unless explicitly requested.

    Sign convention:
        - Positive moisture loads are humidification; negative loads are dehumidification.

    Unit convention:
        - Moisture loads are kg/s, mass totals are kg, and latent energies are kWh.

    Applicability:
        - Applicable to outputs of the v0.15 latent-moisture driver.

    Limitations:
        - Does not aggregate by month, season, humidity category or system mode.

    Raises:
        ValueError: If the input result has an unexpected status.

    Examples:
        >>> storage = MoistureAirStorageInput(1.2, 100.0)
        >>> step = LatentMoistureTimeStepInput(0, 'h0', 0.1, 0.008, 0.0, 0.0, 'setpoint_moisture_content', target_internal_moisture_content_kg_kg=0.010)
        >>> series = run_latent_moisture_time_series_c(LatentMoistureTimeSeriesInput(3600.0, storage, [step], initial_internal_moisture_content_kg_kg=0.010))
        >>> aggregate_latent_moisture_time_series_c(series).actual_step_count
        1

    Tests:
        Unit tests:
            - tests/test_latent_moisture_time_series_driver.py::test_latent_time_series_aggregation_excludes_initialization_by_default
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if time_series_result.status != "completed_latent_moisture_time_series":
        raise ValueError("time_series_result must have status completed_latent_moisture_time_series.")
    actual_loads = [item.humidification_dehumidification_load_kg_s for item in time_series_result.actual_time_step_results]
    initialization_loads = [item.humidification_dehumidification_load_kg_s for item in time_series_result.initialization_step_results]
    included_loads = list(actual_loads)
    if include_initialization_in_totals:
        included_loads = list(initialization_loads) + included_loads
    actual = aggregate_moisture_loads_c(actual_loads, time_series_result.time_interval_s, time_series_result.latent_heat_of_vaporization_j_kg)
    initialization = aggregate_moisture_loads_c(initialization_loads, time_series_result.time_interval_s, time_series_result.latent_heat_of_vaporization_j_kg)
    totals = aggregate_moisture_loads_c(included_loads, time_series_result.time_interval_s, time_series_result.latent_heat_of_vaporization_j_kg)
    ventilation_latent_actual_kwh = sum(item.ventilation_latent_heat_flow_w for item in time_series_result.actual_time_step_results) * (time_series_result.time_interval_s / 3600.0) / 1000.0
    notes = [
        "Actual-period and initialization/warm-up moisture loads are aggregated separately.",
        "Initialization loads are excluded from reported totals unless explicitly requested.",
        "Ventilation latent heat flow from Formula (33) is reported separately from humidification/dehumidification load.",
    ]
    if include_initialization_in_totals:
        notes.append("Initialization/warm-up moisture loads were explicitly included in reported totals.")
    return LatentMoistureAggregationResult(
        status="completed_latent_moisture_aggregation",
        include_initialization_in_totals=bool(include_initialization_in_totals),
        initialization_step_count=len(initialization_loads),
        actual_step_count=len(actual_loads),
        actual_period=actual,
        reported_totals=totals,
        initialization_period=initialization,
        ventilation_latent_heat_actual_kwh=ventilation_latent_actual_kwh,
        notes=notes,
    )


def latent_moisture_step_result_to_dict(result: LatentMoistureStepResult) -> dict[str, Any]:
    """
    Summary:
        Serialize one latent-moisture step result to a JSON-compatible dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement
        Audit ID: CL-52017-026
        Normative status: normative report support

    Mathematical form:
        LatentMoistureStepResult -> dict.

    Parameters:
        result:
            Type: LatentMoistureStepResult
            Unit: dimensionless
            Meaning: Step result to serialize.
            Valid range: valid LatentMoistureStepResult.
            Source: standard_core.latent_moisture_driver.run_latent_moisture_time_series_c

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-compatible step payload.

    Assumptions:
        - The result has already passed driver validation.

    Sign convention:
        - Moisture-load and latent-load signs are preserved.

    Unit convention:
        - Values retain the units documented in the dataclass fields.

    Applicability:
        - Use in runner outputs and reports.

    Limitations:
        - Does not round numerical values.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> storage = MoistureAirStorageInput(1.2, 100.0)
        >>> step = LatentMoistureTimeStepInput(0, 'h0', 0.1, 0.008, 0.0, 0.0, 'setpoint_moisture_content', target_internal_moisture_content_kg_kg=0.010)
        >>> series = run_latent_moisture_time_series_c(LatentMoistureTimeSeriesInput(3600.0, storage, [step], initial_internal_moisture_content_kg_kg=0.010))
        >>> latent_moisture_step_result_to_dict(series.actual_time_step_results[0])['time_index']
        0

    Tests:
        Unit tests:
            - tests/test_latent_moisture_time_series_driver.py::test_latent_time_series_serialization_contains_units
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
        "control_mode": result.control_mode,
        "previous_internal_moisture_content_kg_kg": result.previous_internal_moisture_content_kg_kg,
        "calculated_internal_moisture_content_kg_kg": result.calculated_internal_moisture_content_kg_kg,
        "humidification_dehumidification_load_kg_s": result.humidification_dehumidification_load_kg_s,
        "latent_load_w": result.latent_load_w,
        "ventilation_latent_heat_flow_w": result.ventilation_latent_heat_flow_w,
        "moisture_balance_residual_kg_s": result.moisture_balance_residual_kg_s,
        "moisture_load_status": result.moisture_load_status,
        "notes": list(result.notes),
    }


def latent_moisture_time_series_result_to_dict(result: LatentMoistureTimeSeriesResult) -> dict[str, Any]:
    """
    Summary:
        Serialize a latent-moisture time-series result to a JSON-compatible dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement
        Audit ID: CL-52017-026
        Normative status: normative report support

    Mathematical form:
        LatentMoistureTimeSeriesResult -> dict.

    Parameters:
        result:
            Type: LatentMoistureTimeSeriesResult
            Unit: dimensionless
            Meaning: Time-series result to serialize.
            Valid range: valid LatentMoistureTimeSeriesResult.
            Source: standard_core.latent_moisture_driver.run_latent_moisture_time_series_c

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-compatible time-series payload.

    Assumptions:
        - Initialization and actual-period steps remain separated.

    Sign convention:
        - Signs are serialized without modification.

    Unit convention:
        - Values retain stored units; no conversion is performed here.

    Applicability:
        - Use in run_case.py outputs for v0.15.

    Limitations:
        - Does not aggregate mass or latent energy; use aggregate_latent_moisture_time_series_c.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> storage = MoistureAirStorageInput(1.2, 100.0)
        >>> step = LatentMoistureTimeStepInput(0, 'h0', 0.1, 0.008, 0.0, 0.0, 'setpoint_moisture_content', target_internal_moisture_content_kg_kg=0.010)
        >>> series = run_latent_moisture_time_series_c(LatentMoistureTimeSeriesInput(3600.0, storage, [step], initial_internal_moisture_content_kg_kg=0.010))
        >>> latent_moisture_time_series_result_to_dict(series)['actual_step_count']
        1

    Tests:
        Unit tests:
            - tests/test_latent_moisture_time_series_driver.py::test_latent_time_series_serialization_contains_units
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    initialization = [latent_moisture_step_result_to_dict(item) for item in result.initialization_step_results]
    actual = [latent_moisture_step_result_to_dict(item) for item in result.actual_time_step_results]
    return {
        "status": result.status,
        "time_interval_s": result.time_interval_s,
        "previous_state_mode": result.previous_state_mode,
        "latent_heat_of_vaporization_j_kg": result.latent_heat_of_vaporization_j_kg,
        "initialization_step_count": len(initialization),
        "actual_step_count": len(actual),
        "initialization_step_results": initialization,
        "actual_time_step_results": actual,
        "notes": list(result.notes),
        "units": {
            "moisture_content": "kg/kg(dry air)",
            "moisture_load": "kg/s",
            "latent_load": "W",
            "time_interval": "s",
        },
    }


def moisture_load_aggregation_result_to_dict(result: MoistureLoadAggregationResult) -> dict[str, Any]:
    """
    Summary:
        Serialize a moisture-load aggregation result to a JSON-compatible dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement
        Audit ID: CL-52017-026
        Normative status: normative report support

    Mathematical form:
        MoistureLoadAggregationResult -> dict.

    Parameters:
        result:
            Type: MoistureLoadAggregationResult
            Unit: dimensionless
            Meaning: Aggregation result to serialize.
            Valid range: valid MoistureLoadAggregationResult.
            Source: standard_core.latent_moisture_driver.aggregate_moisture_loads_c

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-compatible moisture aggregation payload.

    Assumptions:
        - Aggregation has already validated all numerical values.

    Sign convention:
        - Signed and split humidification/dehumidification values are preserved.

    Unit convention:
        - Mass is kg and energy is kWh.

    Applicability:
        - Use in machine-readable case outputs and reports.

    Limitations:
        - Does not round values or apply calendar grouping.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> moisture_load_aggregation_result_to_dict(aggregate_moisture_loads_c([0.001], 3600.0))['step_count']
        1

    Tests:
        Unit tests:
            - tests/test_latent_moisture_time_series_driver.py::test_latent_time_series_serialization_contains_units
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return {
        "status": result.status,
        "time_interval_s": result.time_interval_s,
        "step_count": result.step_count,
        "signed_moisture_mass_kg": result.signed_moisture_mass_kg,
        "humidification_mass_kg": result.humidification_mass_kg,
        "dehumidification_mass_kg": result.dehumidification_mass_kg,
        "signed_latent_energy_kwh": result.signed_latent_energy_kwh,
        "humidification_latent_energy_kwh": result.humidification_latent_energy_kwh,
        "dehumidification_latent_energy_kwh": result.dehumidification_latent_energy_kwh,
        "peak_humidification_load_kg_s": result.peak_humidification_load_kg_s,
        "peak_dehumidification_load_kg_s": result.peak_dehumidification_load_kg_s,
        "mean_moisture_load_kg_s": result.mean_moisture_load_kg_s,
        "notes": list(result.notes),
        "units": {"mass": "kg", "moisture_load": "kg/s", "latent_energy": "kWh", "time_interval": "s"},
    }


def latent_moisture_aggregation_result_to_dict(result: LatentMoistureAggregationResult) -> dict[str, Any]:
    """
    Summary:
        Serialize a latent-moisture aggregation result to a JSON-compatible dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement
        Audit ID: CL-52017-026
        Normative status: normative report support

    Mathematical form:
        LatentMoistureAggregationResult -> dict.

    Parameters:
        result:
            Type: LatentMoistureAggregationResult
            Unit: dimensionless
            Meaning: Aggregation result to serialize.
            Valid range: valid LatentMoistureAggregationResult.
            Source: standard_core.latent_moisture_driver.aggregate_latent_moisture_time_series_c

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-compatible actual, initialization and reported-total payload.

    Assumptions:
        - Source time-series result was completed and aggregated with explicit initialization handling.

    Sign convention:
        - Positive humidification and negative dehumidification signs are preserved.

    Unit convention:
        - Mass is kg, moisture load is kg/s and latent energy is kWh.

    Applicability:
        - Use in run_case.py outputs and final reports for v0.15.

    Limitations:
        - Does not include monthly or humidity-bin grouping.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> a = aggregate_moisture_loads_c([0.001], 3600.0)
        >>> r = LatentMoistureAggregationResult('completed_latent_moisture_aggregation', False, 0, 1, a, a, aggregate_moisture_loads_c([], 3600.0), 0.0, [])
        >>> latent_moisture_aggregation_result_to_dict(r)['actual_step_count']
        1

    Tests:
        Unit tests:
            - tests/test_latent_moisture_time_series_driver.py::test_latent_time_series_serialization_contains_units
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return {
        "status": result.status,
        "include_initialization_in_totals": result.include_initialization_in_totals,
        "initialization_step_count": result.initialization_step_count,
        "actual_step_count": result.actual_step_count,
        "actual_period": moisture_load_aggregation_result_to_dict(result.actual_period),
        "reported_totals": moisture_load_aggregation_result_to_dict(result.reported_totals),
        "initialization_period": moisture_load_aggregation_result_to_dict(result.initialization_period),
        "ventilation_latent_heat_actual_kwh": result.ventilation_latent_heat_actual_kwh,
        "notes": list(result.notes),
    }


def latent_moisture_report_markdown_c(case_id: str, time_series_result: LatentMoistureTimeSeriesResult, aggregation_result: LatentMoistureAggregationResult) -> str:
    """
    Summary:
        Create a Markdown report for latent-moisture time-series and aggregation results.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement
        Audit ID: CL-52017-026
        Normative status: normative report support

    Mathematical form:
        time-series payload + aggregation payload -> markdown summary.

    Parameters:
        case_id:
            Type: str
            Unit: dimensionless
            Meaning: Case identifier used in the report title.
            Valid range: non-empty string.
            Source: input case file
        time_series_result:
            Type: LatentMoistureTimeSeriesResult
            Unit: dimensionless
            Meaning: Completed time-series result to report.
            Valid range: valid LatentMoistureTimeSeriesResult.
            Source: standard_core.latent_moisture_driver.run_latent_moisture_time_series_c
        aggregation_result:
            Type: LatentMoistureAggregationResult
            Unit: dimensionless
            Meaning: Aggregated moisture-load result to report.
            Valid range: valid LatentMoistureAggregationResult.
            Source: standard_core.latent_moisture_driver.aggregate_latent_moisture_time_series_c

    Returns:
        Type: str
        Unit: dimensionless
        Meaning: Markdown report body.

    Assumptions:
        - Time-series and aggregation results refer to the same run.

    Sign convention:
        - Positive moisture load is humidification and negative load is dehumidification.

    Unit convention:
        - Moisture mass is kg, latent energy is kWh, and heat flow is W.

    Applicability:
        - Use in v0.15 runner reports.

    Limitations:
        - The report is textual and does not include charts.

    Raises:
        ValueError: If case_id is empty.

    Examples:
        >>> storage = MoistureAirStorageInput(1.2, 100.0)
        >>> step = LatentMoistureTimeStepInput(0, 'h0', 0.1, 0.008, 0.0, 0.0, 'setpoint_moisture_content', target_internal_moisture_content_kg_kg=0.010)
        >>> ts = run_latent_moisture_time_series_c(LatentMoistureTimeSeriesInput(3600.0, storage, [step], initial_internal_moisture_content_kg_kg=0.010))
        >>> '# Latent moisture report' in latent_moisture_report_markdown_c('case', ts, aggregate_latent_moisture_time_series_c(ts))
        True

    Tests:
        Unit tests:
            - tests/test_latent_moisture_time_series_driver.py::test_latent_moisture_markdown_report_contains_key_values
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not case_id:
        raise ValueError("case_id must be a non-empty string.")
    actual = aggregation_result.actual_period
    totals = aggregation_result.reported_totals
    return "\n".join([
        f"# Latent moisture report - {case_id}",
        "",
        "Model scope: ISO 52017-1 Formulae (33)-(34) hourly/subhourly latent-moisture post-processing support.",
        "",
        f"Time interval [s]: `{time_series_result.time_interval_s}`",
        f"Previous-state mode: `{time_series_result.previous_state_mode}`",
        f"Latent heat of vaporization [J/kg]: `{time_series_result.latent_heat_of_vaporization_j_kg}`",
        f"Initialization included in reported totals: `{aggregation_result.include_initialization_in_totals}`",
        f"Initialization steps: `{aggregation_result.initialization_step_count}`",
        f"Actual steps: `{aggregation_result.actual_step_count}`",
        "",
        "## Actual period",
        "",
        f"- Humidification mass: `{actual.humidification_mass_kg}` kg",
        f"- Dehumidification mass magnitude: `{actual.dehumidification_mass_kg}` kg",
        f"- Signed moisture mass: `{actual.signed_moisture_mass_kg}` kg",
        f"- Humidification latent energy: `{actual.humidification_latent_energy_kwh}` kWh",
        f"- Dehumidification latent energy magnitude: `{actual.dehumidification_latent_energy_kwh}` kWh",
        f"- Formula (33) ventilation latent heat, actual period: `{aggregation_result.ventilation_latent_heat_actual_kwh}` kWh",
        "",
        "## Reported totals",
        "",
        f"- Humidification mass: `{totals.humidification_mass_kg}` kg",
        f"- Dehumidification mass magnitude: `{totals.dehumidification_mass_kg}` kg",
        f"- Signed latent energy: `{totals.signed_latent_energy_kwh}` kWh",
        "",
        "Notes:",
        *[f"- {note}" for note in aggregation_result.notes],
        "",
    ])


def _finite(value: float | int | None) -> bool:
    return value is not None and isfinite(float(value))


def _validate_storage_input(storage_input: MoistureAirStorageInput) -> None:
    if not _finite(storage_input.dry_air_density_kg_m3) or storage_input.dry_air_density_kg_m3 <= 0.0:
        raise ValueError("dry_air_density_kg_m3 must be finite and > 0.")
    if not _finite(storage_input.internal_air_volume_m3) or storage_input.internal_air_volume_m3 <= 0.0:
        raise ValueError("internal_air_volume_m3 must be finite and > 0.")


def _validate_common_moisture_terms(time_interval_s: float, previous_internal_moisture_content_kg_kg: float, volume_air_flow_rate_m3_s: float, supply_moisture_content_kg_kg: float) -> None:
    if not _finite(time_interval_s) or time_interval_s <= 0.0 or time_interval_s > 3600.0:
        raise ValueError("time_interval_s must be finite and within hourly/subhourly range 0 < dt <= 3600 s.")
    if not _finite(previous_internal_moisture_content_kg_kg) or previous_internal_moisture_content_kg_kg < 0.0:
        raise ValueError("previous_internal_moisture_content_kg_kg must be finite and non-negative.")
    if not _finite(volume_air_flow_rate_m3_s) or volume_air_flow_rate_m3_s < 0.0:
        raise ValueError("volume_air_flow_rate_m3_s must be finite and non-negative.")
    if not _finite(supply_moisture_content_kg_kg) or supply_moisture_content_kg_kg < 0.0:
        raise ValueError("supply_moisture_content_kg_kg must be finite and non-negative.")


def _validate_step_input(step: LatentMoistureTimeStepInput) -> None:
    if not isinstance(step.time_index, int) or step.time_index < 0:
        raise ValueError("time_index must be a non-negative integer.")
    if step.role not in {"initialization", "actual"}:
        raise ValueError("step role must be 'initialization' or 'actual'.")
    if step.control_mode not in {"setpoint_moisture_content", "prescribed_moisture_load"}:
        raise ValueError("control_mode must be setpoint_moisture_content or prescribed_moisture_load.")
    if not _finite(step.volume_air_flow_rate_m3_s) or step.volume_air_flow_rate_m3_s < 0.0:
        raise ValueError("volume_air_flow_rate_m3_s must be finite and non-negative.")
    if not _finite(step.supply_moisture_content_kg_kg) or step.supply_moisture_content_kg_kg < 0.0:
        raise ValueError("supply_moisture_content_kg_kg must be finite and non-negative.")
    if not _finite(step.internal_moisture_production_kg_s):
        raise ValueError("internal_moisture_production_kg_s must be finite.")
    if not _finite(step.moisture_absorption_kg_s):
        raise ValueError("moisture_absorption_kg_s must be finite and explicitly provided.")
    if step.control_mode == "setpoint_moisture_content":
        if step.target_internal_moisture_content_kg_kg is None or not _finite(step.target_internal_moisture_content_kg_kg) or step.target_internal_moisture_content_kg_kg < 0.0:
            raise ValueError("setpoint_moisture_content mode requires a non-negative target_internal_moisture_content_kg_kg.")
    if step.control_mode == "prescribed_moisture_load":
        if step.prescribed_moisture_load_kg_s is None or not _finite(step.prescribed_moisture_load_kg_s):
            raise ValueError("prescribed_moisture_load mode requires finite prescribed_moisture_load_kg_s.")
    if step.previous_internal_moisture_content_kg_kg is not None and (not _finite(step.previous_internal_moisture_content_kg_kg) or step.previous_internal_moisture_content_kg_kg < 0.0):
        raise ValueError("previous_internal_moisture_content_kg_kg must be finite and non-negative when supplied.")


def _validate_time_series_input(time_series_input: LatentMoistureTimeSeriesInput) -> None:
    _validate_storage_input(time_series_input.storage_input)
    if not _finite(time_series_input.time_interval_s) or time_series_input.time_interval_s <= 0.0 or time_series_input.time_interval_s > 3600.0:
        raise ValueError("time_interval_s must be finite and within hourly/subhourly range 0 < dt <= 3600 s.")
    if not time_series_input.time_steps:
        raise ValueError("time_steps must not be empty.")
    if not isinstance(time_series_input.initialization_step_count, int) or time_series_input.initialization_step_count < 0:
        raise ValueError("initialization_step_count must be a non-negative integer.")
    if time_series_input.initialization_step_count > len(time_series_input.time_steps):
        raise ValueError("initialization_step_count cannot exceed number of time steps.")
    if time_series_input.previous_state_mode not in {"carry_forward_solution", "explicit_per_step"}:
        raise ValueError("previous_state_mode must be carry_forward_solution or explicit_per_step.")
    if time_series_input.previous_state_mode == "carry_forward_solution":
        if time_series_input.initial_internal_moisture_content_kg_kg is None or not _finite(time_series_input.initial_internal_moisture_content_kg_kg) or time_series_input.initial_internal_moisture_content_kg_kg < 0.0:
            raise ValueError("carry_forward_solution requires finite non-negative initial_internal_moisture_content_kg_kg.")
    if not _finite(time_series_input.latent_heat_of_vaporization_j_kg) or time_series_input.latent_heat_of_vaporization_j_kg <= 0.0:
        raise ValueError("latent_heat_of_vaporization_j_kg must be finite and > 0.")


def _resolve_step_role(step: LatentMoistureTimeStepInput, position: int, initialization_step_count: int) -> str:
    if step.role == "initialization":
        return "initialization"
    if position < initialization_step_count:
        return "initialization"
    return "actual"


def _resolve_previous_moisture_content(time_series_input: LatentMoistureTimeSeriesInput, step: LatentMoistureTimeStepInput, carried_previous: float | None) -> float:
    if time_series_input.previous_state_mode == "explicit_per_step":
        if step.previous_internal_moisture_content_kg_kg is None or not _finite(step.previous_internal_moisture_content_kg_kg) or step.previous_internal_moisture_content_kg_kg < 0.0:
            raise ValueError("explicit_per_step mode requires previous_internal_moisture_content_kg_kg for every step.")
        return float(step.previous_internal_moisture_content_kg_kg)
    if carried_previous is None or not _finite(carried_previous) or carried_previous < 0.0:
        raise ValueError("carry_forward_solution requires a finite non-negative carried previous moisture content.")
    return float(carried_previous)


def _moisture_load_status(moisture_load_kg_s: float) -> str:
    if moisture_load_kg_s > 0.0:
        return "humidification"
    if moisture_load_kg_s < 0.0:
        return "dehumidification"
    return "neutral"
