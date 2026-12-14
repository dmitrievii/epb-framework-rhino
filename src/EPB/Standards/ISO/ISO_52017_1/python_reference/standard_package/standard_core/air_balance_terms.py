"""Derived internal-air balance terms for ISO 52017-1 Formula (3)."""

from __future__ import annotations

from dataclasses import dataclass, field
from math import isfinite
from typing import Any

from .coefficient_builder import AirBalanceInput, InternalSurfaceBalanceInput, SurfaceAirCoefficientBuildResult, build_and_optionally_solve_surface_air_global_balance_c, surface_air_build_result_to_dict
from .thermal_bridges import thermal_bridge_heat_transfer_w_k


@dataclass(frozen=True)
class VentilationAirTermInput:
    """
    Summary:
        Input data structure for expanding Formula (32) ventilation heat flow into air-row known and linear terms.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.8
        Table/Equation: Formula (32)
        Audit ID: EQ-52017-032

    Fields:
        air_specific_heat_j_kgk:
            Type: float
            Unit: J/(kg K)
            Meaning: Specific heat capacity of supply air.
            Required: yes
            Default: none
            Valid range: > 0.
        dry_air_density_kg_m3:
            Type: float
            Unit: kg/m3
            Meaning: Density of dry air used consistently with the volume flow rate.
            Required: yes
            Default: none
            Valid range: > 0.
        volume_air_flow_rate_m3_s:
            Type: float
            Unit: m3/s
            Meaning: Total air volume flow rate entering the zone.
            Required: yes
            Default: none
            Valid range: >= 0.
        supply_air_temperature_c:
            Type: float
            Unit: degC
            Meaning: Supply air temperature.
            Required: yes
            Default: none
            Valid range: finite real number.
        reference_internal_air_temperature_c:
            Type: float | None
            Unit: degC
            Meaning: Optional reference internal air temperature for reporting the resulting Formula (32) heat flow.
            Required: no
            Default: None
            Valid range: finite real number or None.
        source_note:
            Type: str
            Unit: dimensionless
            Meaning: Traceability note for airflow and supply-temperature source.
            Required: no
            Default: empty string
            Valid range: String.

    Validation:
        - Specific heat capacity and density shall be positive.
        - Volume flow rate shall be non-negative.
        - Temperatures shall be finite if provided.

    Used by:
        - standard_core.air_balance_terms.calculate_ventilation_air_term_c
        - standard_core.air_balance_terms.build_derived_air_balance_terms_c
    """

    air_specific_heat_j_kgk: float
    dry_air_density_kg_m3: float
    volume_air_flow_rate_m3_s: float
    supply_air_temperature_c: float
    reference_internal_air_temperature_c: float | None = None
    source_note: str = ""


@dataclass(frozen=True)
class ThermalBridgeAirTermInput:
    """
    Summary:
        Input data structure for expanding Formulae (17)-(18) thermal-bridge heat flow into air-row known and linear terms.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.3
        Table/Equation: Formulae (17) and (18)
        Audit ID: EQ-52017-017; EQ-52017-018

    Fields:
        linear_bridge_lengths_m:
            Type: list[float]
            Unit: m
            Meaning: Lengths of linear thermal bridges.
            Required: yes
            Default: none
            Valid range: each value >= 0.
        linear_thermal_transmittances_w_mk:
            Type: list[float]
            Unit: W/(m K)
            Meaning: Linear thermal transmittances of the corresponding bridges.
            Required: yes
            Default: none
            Valid range: finite real numbers.
        point_thermal_transmittances_w_k:
            Type: list[float]
            Unit: W/K
            Meaning: Point thermal transmittances included in Formula (18).
            Required: no
            Default: empty list
            Valid range: finite real numbers.
        external_air_temperature_c:
            Type: float
            Unit: degC
            Meaning: External air temperature in Formula (17).
            Required: yes
            Default: none
            Valid range: finite real number.
        reference_internal_air_temperature_c:
            Type: float | None
            Unit: degC
            Meaning: Optional reference internal air temperature for reporting the resulting Formula (17) heat flow.
            Required: no
            Default: None
            Valid range: finite real number or None.
        source_note:
            Type: str
            Unit: dimensionless
            Meaning: Traceability note for thermal-bridge source data.
            Required: no
            Default: empty string
            Valid range: String.

    Validation:
        - Linear bridge arrays shall have equal length.
        - Lengths shall be non-negative and coefficients finite.
        - Temperatures shall be finite if provided.

    Used by:
        - standard_core.air_balance_terms.calculate_thermal_bridge_air_term_c
        - standard_core.air_balance_terms.build_derived_air_balance_terms_c
    """

    linear_bridge_lengths_m: list[float]
    linear_thermal_transmittances_w_mk: list[float]
    point_thermal_transmittances_w_k: list[float] = field(default_factory=list)
    external_air_temperature_c: float = 0.0
    reference_internal_air_temperature_c: float | None = None
    source_note: str = ""


@dataclass(frozen=True)
class PrescribedSensibleLoadInput:
    """
    Summary:
        Input data structure for converting a prescribed sensible heating/cooling load into its convective air component.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.7
        Table/Equation: Formula (3) load component and Formula (4) radiative load component
        Audit ID: EQ-52017-003; EQ-52017-004; EQ-52017-006

    Fields:
        total_sensible_load_w:
            Type: float
            Unit: W
            Meaning: Prescribed sensible heating or cooling load for the time step.
            Required: yes
            Default: none
            Valid range: finite real number.
        convective_fraction:
            Type: float
            Unit: dimensionless
            Meaning: Fraction of the prescribed sensible load assigned to the internal-air balance.
            Required: yes
            Default: none
            Valid range: 0 <= value <= 1.
        source_note:
            Type: str
            Unit: dimensionless
            Meaning: Traceability note for the system/control split.
            Required: no
            Default: empty string
            Valid range: String.

    Validation:
        - total_sensible_load_w shall be finite.
        - convective_fraction shall be finite and within [0, 1].

    Used by:
        - standard_core.air_balance_terms.calculate_convective_sensible_load_component_w
        - standard_core.air_balance_terms.build_derived_air_balance_terms_c
    """

    total_sensible_load_w: float
    convective_fraction: float
    source_note: str = ""


@dataclass(frozen=True)
class AirLinearTermResult:
    """
    Summary:
        Result data structure for one linear internal-air heat-flow term.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2
        Table/Equation: Formula (3) linearized source term
        Audit ID: EQ-52017-003

    Fields:
        known_heat_flow_to_air_w:
            Type: float
            Unit: W
            Meaning: Known part of the heat-flow term, positive to the internal air.
            Required: yes
            Default: none
            Valid range: finite real number.
        air_temperature_coefficient_w_k:
            Type: float
            Unit: W/K
            Meaning: Coefficient multiplying the internal-air temperature in the Formula (3) residual.
            Required: yes
            Default: none
            Valid range: finite real number.
        heat_flow_at_reference_w:
            Type: float | None
            Unit: W
            Meaning: Optional reported heat flow at a supplied reference internal air temperature.
            Required: no
            Default: None
            Valid range: finite real number or None.
        source_audit_id:
            Type: str
            Unit: dimensionless
            Meaning: Audit identifier of the formula that generated the term.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        notes:
            Type: list[str]
            Unit: dimensionless
            Meaning: Traceability and sign-convention notes.
            Required: yes
            Default: none
            Valid range: List of strings.

    Validation:
        - Numeric values shall be finite where not None.
        - source_audit_id shall be non-empty.

    Used by:
        - standard_core.air_balance_terms.calculate_ventilation_air_term_c
        - standard_core.air_balance_terms.calculate_thermal_bridge_air_term_c
    """

    known_heat_flow_to_air_w: float
    air_temperature_coefficient_w_k: float
    heat_flow_at_reference_w: float | None
    source_audit_id: str
    notes: list[str]


@dataclass(frozen=True)
class DerivedAirBalanceTermsInput:
    """
    Summary:
        Input data structure for deriving the known and linear internal-air terms in Formula (3).

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2, 6.4.5.3, 6.4.5.6, 6.4.5.7 and 6.4.5.8
        Table/Equation: Formulae (3), (17), (18) and (32)
        Audit ID: EQ-52017-003; EQ-52017-017; EQ-52017-018; EQ-52017-032

    Fields:
        ventilation_terms:
            Type: list[VentilationAirTermInput]
            Unit: dimensionless
            Meaning: Ventilation heat-flow terms to expand from Formula (32).
            Required: no
            Default: empty list
            Valid range: Valid ventilation term inputs.
        thermal_bridge_terms:
            Type: list[ThermalBridgeAirTermInput]
            Unit: dimensionless
            Meaning: Thermal bridge terms to expand from Formulae (17)-(18).
            Required: no
            Default: empty list
            Valid range: Valid thermal bridge term inputs.
        convective_internal_gain_w:
            Type: float
            Unit: W
            Meaning: Convective fraction of internal sources included directly in Formula (3).
            Required: no
            Default: 0.0
            Valid range: finite real number.
        solar_to_air_heat_flow_w:
            Type: float
            Unit: W
            Meaning: Solar-to-air heat flow from Formula (25) or an upstream builder.
            Required: no
            Default: 0.0
            Valid range: finite real number.
        ventilated_air_layer_heat_flow_w:
            Type: float
            Unit: W
            Meaning: Heat flow due to air entering the zone through ventilated air layers, if supplied.
            Required: no
            Default: 0.0
            Valid range: finite real number.
        prescribed_sensible_load:
            Type: PrescribedSensibleLoadInput | None
            Unit: dimensionless
            Meaning: Optional prescribed sensible load and convective fraction.
            Required: no
            Default: None
            Valid range: Valid load input or None.
        air_capacity_heat_flow_w:
            Type: float
            Unit: W
            Meaning: Optional right-hand-side air-capacity term carried into Formula (3).
            Required: no
            Default: 0.0
            Valid range: finite real number.
        source_note:
            Type: str
            Unit: dimensionless
            Meaning: Traceability note for the aggregate air-term set.
            Required: no
            Default: empty string
            Valid range: String.

    Validation:
        - All scalar heat flows shall be finite.
        - Nested term inputs shall pass their own validation.

    Used by:
        - standard_core.air_balance_terms.build_derived_air_balance_terms_c
        - standard_core.air_balance_terms.build_surface_air_system_with_derived_air_balance_terms_c
    """

    ventilation_terms: list[VentilationAirTermInput] = field(default_factory=list)
    thermal_bridge_terms: list[ThermalBridgeAirTermInput] = field(default_factory=list)
    convective_internal_gain_w: float = 0.0
    solar_to_air_heat_flow_w: float = 0.0
    ventilated_air_layer_heat_flow_w: float = 0.0
    prescribed_sensible_load: PrescribedSensibleLoadInput | None = None
    air_capacity_heat_flow_w: float = 0.0
    source_note: str = ""


@dataclass(frozen=True)
class DerivedAirBalanceTermsResult:
    """
    Summary:
        Result data structure for derived Formula (3) internal-air known and linear terms.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2, 6.4.5.3, 6.4.5.6, 6.4.5.7 and 6.4.5.8
        Table/Equation: Formulae (3), (17), (18) and (32)
        Audit ID: EQ-52017-003; EQ-52017-017; EQ-52017-018; EQ-52017-032

    Fields:
        known_heat_flow_to_air_w:
            Type: float
            Unit: W
            Meaning: Aggregate known heat-flow term, positive to the internal air.
            Required: yes
            Default: none
            Valid range: finite real number.
        additional_air_temperature_coefficient_w_k:
            Type: float
            Unit: W/K
            Meaning: Aggregate coefficient on the internal-air temperature.
            Required: yes
            Default: none
            Valid range: finite real number.
        air_capacity_heat_flow_w:
            Type: float
            Unit: W
            Meaning: Air-capacity term to be subtracted by the Formula (3) row builder.
            Required: yes
            Default: none
            Valid range: finite real number.
        components:
            Type: dict[str, Any]
            Unit: mixed
            Meaning: Component-level audit details.
            Required: yes
            Default: none
            Valid range: JSON-serializable dictionary.
        notes:
            Type: list[str]
            Unit: dimensionless
            Meaning: Traceability and limitation notes.
            Required: yes
            Default: none
            Valid range: List of strings.

    Validation:
        - Aggregate numeric fields shall be finite.
        - components shall contain the source terms used in the aggregation.

    Used by:
        - standard_core.air_balance_terms.derived_air_balance_terms_to_air_balance_input_c
        - standard_core.runner_support.run_case_file
    """

    known_heat_flow_to_air_w: float
    additional_air_temperature_coefficient_w_k: float
    air_capacity_heat_flow_w: float
    components: dict[str, Any]
    notes: list[str]


@dataclass(frozen=True)
class SurfaceAirDerivedAirTermsBuildResult:
    """
    Summary:
        Result data structure for a Formula (10) surface-air system with derived Formula (3) air terms.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2 and 6.4.4
        Table/Equation: Formula (3) and Formula (10)
        Audit ID: EQ-52017-003; EQ-52017-010

    Fields:
        derived_air_terms:
            Type: DerivedAirBalanceTermsResult
            Unit: dimensionless
            Meaning: Derived known and linear air terms used in the air row.
            Required: yes
            Default: none
            Valid range: Valid derived air-term result.
        derived_air_balance_input:
            Type: AirBalanceInput
            Unit: dimensionless
            Meaning: AirBalanceInput passed to the surface-air coefficient builder.
            Required: yes
            Default: none
            Valid range: Valid AirBalanceInput.
        surface_air_result:
            Type: SurfaceAirCoefficientBuildResult
            Unit: dimensionless
            Meaning: Assembled and optionally solved Formula (10) system.
            Required: yes
            Default: none
            Valid range: Valid coefficient-builder result.
        notes:
            Type: list[str]
            Unit: dimensionless
            Meaning: Build-level traceability notes.
            Required: yes
            Default: none
            Valid range: List of strings.

    Validation:
        - surface_air_result shall be produced by the audited coefficient builder.
        - derived_air_balance_input shall preserve the aggregate terms from derived_air_terms.

    Used by:
        - standard_core.air_balance_terms.build_surface_air_system_with_derived_air_balance_terms_c
        - standard_core.runner_support.run_case_file
    """

    derived_air_terms: DerivedAirBalanceTermsResult
    derived_air_balance_input: AirBalanceInput
    surface_air_result: SurfaceAirCoefficientBuildResult
    notes: list[str]


def calculate_ventilation_air_term_c(ventilation_input: VentilationAirTermInput) -> AirLinearTermResult:
    """
    Summary:
        Expand Formula (32) sensible ventilation heat flow into a known supply term and an internal-air-temperature coefficient.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.8
        Annex: None
        Equation/Table: Formula (32)
        Audit ID: EQ-52017-032
        Normative status: normative

    Mathematical form:
        Phi_V = H_V * theta_sup_a - H_V * theta_int_a, with H_V = c_a * rho_a * q_V_in

    Parameters:
        ventilation_input:
            Type: VentilationAirTermInput
            Unit: dimensionless
            Meaning: Air properties, volume flow rate and supply temperature for Formula (32).
            Valid range: Validated dataclass instance.
            Source: ventilation, infiltration or air-handling input

    Returns:
        Type: AirLinearTermResult
        Unit: mixed W and W/K
        Meaning: Known heat flow and linear air-temperature coefficient for the air-balance row.

    Assumptions:
        - Air properties and air volume flow rate are already consistent, as required by the standard note below Formula (32).
        - Supply air temperature is known for the time step.

    Sign convention:
        - Positive known heat flow is to the internal air.
        - The internal-air-temperature coefficient is negative for positive incoming air flow.

    Unit convention:
        - J/(kg K) * kg/m3 * m3/s gives W/K.
        - Celsius temperature differences are used as Kelvin differences.

    Applicability:
        - Applicable to one-zone Formula (3) row assembly for hourly or subhourly time steps.

    Limitations:
        - Does not calculate airflow rates, pressure coupling, heat recovery or air-handling unit behaviour.

    Raises:
        ValueError: If airflow, air properties or temperatures are invalid.

    Examples:
        >>> term = calculate_ventilation_air_term_c(VentilationAirTermInput(1000.0, 1.0, 0.05, 10.0, 20.0))
        >>> term.known_heat_flow_to_air_w
        500.0

    Tests:
        Unit tests:
            - tests/test_air_balance_terms.py::test_calculate_ventilation_air_term_linearization
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _validate_ventilation_input(ventilation_input)
    heat_transfer_w_k = ventilation_input.air_specific_heat_j_kgk * ventilation_input.dry_air_density_kg_m3 * ventilation_input.volume_air_flow_rate_m3_s
    known_w = heat_transfer_w_k * ventilation_input.supply_air_temperature_c
    coefficient_w_k = -heat_transfer_w_k
    heat_flow_at_reference_w = None
    if ventilation_input.reference_internal_air_temperature_c is not None:
        heat_flow_at_reference_w = heat_transfer_w_k * (ventilation_input.supply_air_temperature_c - ventilation_input.reference_internal_air_temperature_c)
    return AirLinearTermResult(
        known_heat_flow_to_air_w=known_w,
        air_temperature_coefficient_w_k=coefficient_w_k,
        heat_flow_at_reference_w=heat_flow_at_reference_w,
        source_audit_id="EQ-52017-032",
        notes=["Formula (32) expanded into H_V*theta_sup_a - H_V*theta_int_a for Formula (3) assembly."],
    )


def calculate_thermal_bridge_air_term_c(thermal_bridge_input: ThermalBridgeAirTermInput) -> AirLinearTermResult:
    """
    Summary:
        Expand Formulae (17)-(18) thermal-bridge heat flow into a known external-temperature term and an internal-air-temperature coefficient.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.3
        Annex: None
        Equation/Table: Formulae (17) and (18)
        Audit ID: EQ-52017-017; EQ-52017-018
        Normative status: normative

    Mathematical form:
        Phi_tb = H_tb * theta_int_a - H_tb * theta_e_a, with H_tb = sum(l_k*Psi_k) + sum(chi_j)

    Parameters:
        thermal_bridge_input:
            Type: ThermalBridgeAirTermInput
            Unit: dimensionless
            Meaning: Linear/point bridge data and external air temperature.
            Valid range: Validated dataclass instance.
            Source: thermal-bridge input or external bridge assessment

    Returns:
        Type: AirLinearTermResult
        Unit: mixed W and W/K
        Meaning: Known heat flow and linear air-temperature coefficient for the air-balance row.

    Assumptions:
        - Thermal bridges have no heat capacity.
        - The internal reference temperature in Formula (17) is represented by the internal-air unknown in Formula (3).

    Sign convention:
        - Uses the printed Formula (17) direction H_tb*(theta_i - theta_e_a).
        - The known part is negative when external_air_temperature_c is positive.

    Unit convention:
        - W/K multiplied by a Celsius temperature difference gives W.

    Applicability:
        - Applicable when linear and point thermal bridge values are supplied explicitly.

    Limitations:
        - Does not calculate Psi or chi values from geometry and does not redistribute bridge heat to surfaces.

    Raises:
        ValueError: If bridge arrays, coefficients or temperatures are invalid.

    Examples:
        >>> term = calculate_thermal_bridge_air_term_c(ThermalBridgeAirTermInput([2.0], [0.5], [], 0.0, 20.0))
        >>> term.air_temperature_coefficient_w_k
        1.0

    Tests:
        Unit tests:
            - tests/test_air_balance_terms.py::test_calculate_thermal_bridge_air_term_linearization
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _validate_thermal_bridge_input(thermal_bridge_input)
    heat_transfer_w_k = thermal_bridge_heat_transfer_w_k(
        thermal_bridge_input.linear_bridge_lengths_m,
        thermal_bridge_input.linear_thermal_transmittances_w_mk,
        thermal_bridge_input.point_thermal_transmittances_w_k,
    )
    known_w = -heat_transfer_w_k * thermal_bridge_input.external_air_temperature_c
    coefficient_w_k = heat_transfer_w_k
    heat_flow_at_reference_w = None
    if thermal_bridge_input.reference_internal_air_temperature_c is not None:
        heat_flow_at_reference_w = heat_transfer_w_k * (thermal_bridge_input.reference_internal_air_temperature_c - thermal_bridge_input.external_air_temperature_c)
    return AirLinearTermResult(
        known_heat_flow_to_air_w=known_w,
        air_temperature_coefficient_w_k=coefficient_w_k,
        heat_flow_at_reference_w=heat_flow_at_reference_w,
        source_audit_id="EQ-52017-017;EQ-52017-018",
        notes=["Formulae (17)-(18) expanded as H_tb*theta_int_a - H_tb*theta_e_a for Formula (3) assembly."],
    )


def calculate_convective_sensible_load_component_w(load_input: PrescribedSensibleLoadInput) -> float:
    """
    Summary:
        Calculate the convective component of a prescribed sensible heating or cooling load for Formula (3).

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.7
        Annex: None
        Equation/Table: Formula (3) convective load component and Formula (4) radiative load component
        Audit ID: EQ-52017-003; EQ-52017-004; EQ-52017-006
        Normative status: normative concept with application-specific split

    Mathematical form:
        Phi_HC_ld_c = f_c * Phi_HC_ld

    Parameters:
        load_input:
            Type: PrescribedSensibleLoadInput
            Unit: dimensionless
            Meaning: Total sensible load and explicit convective fraction.
            Valid range: Validated dataclass instance.
            Source: system/control input or application standard

    Returns:
        Type: float
        Unit: W
        Meaning: Convective part of the prescribed sensible load.

    Assumptions:
        - The convective fraction is explicitly supplied by the caller and is not a hidden default.
        - The remaining fraction, if any, is not automatically placed into surface rows by this air-term builder.

    Sign convention:
        - Positive load is heat supplied to the zone; negative load may represent cooling extraction.

    Unit convention:
        - The load remains in W.

    Applicability:
        - Applicable when a prescribed load split is available for a time step.

    Limitations:
        - Does not determine the load from setpoint control and does not distribute the radiative load component.

    Raises:
        ValueError: If total load is not finite or convective fraction is outside [0, 1].

    Examples:
        >>> calculate_convective_sensible_load_component_w(PrescribedSensibleLoadInput(100.0, 0.8))
        80.0

    Tests:
        Unit tests:
            - tests/test_air_balance_terms.py::test_calculate_convective_sensible_load_component
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _validate_load_input(load_input)
    return load_input.total_sensible_load_w * load_input.convective_fraction


def build_derived_air_balance_terms_c(air_terms_input: DerivedAirBalanceTermsInput) -> DerivedAirBalanceTermsResult:
    """
    Summary:
        Aggregate derived Formula (3) air-balance terms from ventilation, internal gains, solar-to-air flow, thermal bridges, air-layer flow and prescribed load split.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2, 6.4.5.3, 6.4.5.6, 6.4.5.7 and 6.4.5.8
        Annex: None
        Equation/Table: Formulae (3), (17), (18), (25) and (32)
        Audit ID: EQ-52017-003; EQ-52017-017; EQ-52017-018; EQ-52017-025; EQ-52017-032
        Normative status: normative equations with explicit application inputs

    Mathematical form:
        Phi_known = sum(Phi_V_known) + Phi_int_c + Phi_sa + Phi_va + Phi_HC_ld_c + sum(Phi_tb_known)
        a_air = sum(a_V) + sum(a_tb)

    Parameters:
        air_terms_input:
            Type: DerivedAirBalanceTermsInput
            Unit: dimensionless
            Meaning: Component inputs for the internal-air balance row.
            Valid range: Validated dataclass instance.
            Source: user input, upstream audited builders or application standard

    Returns:
        Type: DerivedAirBalanceTermsResult
        Unit: mixed W and W/K
        Meaning: Aggregate known heat-flow value, linear air coefficient and component audit details.

    Assumptions:
        - Solar-to-air heat flow is supplied by Formula (25) or an upstream builder and is not recalculated here.
        - Convective internal gains are already separated from radiative internal gains.
        - Thermal-bridge internal reference temperature is represented by the internal-air unknown.

    Sign convention:
        - Positive heat-flow components are positive to the internal air in Formula (3).
        - Ventilation contributes a negative air-temperature coefficient for positive incoming flow.

    Unit convention:
        - No unit conversion is performed; all heat flows are W and coefficients are W/K.

    Applicability:
        - Use for one time-step Formula (3) coefficient assembly in a single-zone model.

    Limitations:
        - Does not calculate airflow rates, internal-gain schedules, solar preprocessing, HVAC controls or thermal-bridge coefficients.

    Raises:
        ValueError: If any input scalar or nested term is invalid.

    Examples:
        >>> inp = DerivedAirBalanceTermsInput(ventilation_terms=[VentilationAirTermInput(1000.0, 1.0, 0.05, 10.0)], convective_internal_gain_w=300.0)
        >>> build_derived_air_balance_terms_c(inp).known_heat_flow_to_air_w
        800.0

    Tests:
        Unit tests:
            - tests/test_air_balance_terms.py::test_build_derived_air_balance_terms_aggregates_components
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _validate_derived_input(air_terms_input)
    known_w = 0.0
    coefficient_w_k = 0.0
    ventilation_payloads: list[dict[str, Any]] = []
    for term_input in air_terms_input.ventilation_terms:
        result = calculate_ventilation_air_term_c(term_input)
        known_w += result.known_heat_flow_to_air_w
        coefficient_w_k += result.air_temperature_coefficient_w_k
        ventilation_payloads.append(_linear_result_to_dict(result))

    thermal_bridge_payloads: list[dict[str, Any]] = []
    for term_input in air_terms_input.thermal_bridge_terms:
        result = calculate_thermal_bridge_air_term_c(term_input)
        known_w += result.known_heat_flow_to_air_w
        coefficient_w_k += result.air_temperature_coefficient_w_k
        thermal_bridge_payloads.append(_linear_result_to_dict(result))

    convective_load_w = 0.0
    if air_terms_input.prescribed_sensible_load is not None:
        convective_load_w = calculate_convective_sensible_load_component_w(air_terms_input.prescribed_sensible_load)

    known_w += air_terms_input.convective_internal_gain_w
    known_w += air_terms_input.solar_to_air_heat_flow_w
    known_w += air_terms_input.ventilated_air_layer_heat_flow_w
    known_w += convective_load_w

    components = {
        "ventilation_terms": ventilation_payloads,
        "thermal_bridge_terms": thermal_bridge_payloads,
        "convective_internal_gain_w": air_terms_input.convective_internal_gain_w,
        "solar_to_air_heat_flow_w": air_terms_input.solar_to_air_heat_flow_w,
        "ventilated_air_layer_heat_flow_w": air_terms_input.ventilated_air_layer_heat_flow_w,
        "convective_sensible_load_w": convective_load_w,
        "air_capacity_heat_flow_w": air_terms_input.air_capacity_heat_flow_w,
    }
    notes = [
        "Formula (3) air terms derived before calling the generic surface-air coefficient builder.",
        "Application-specific quantities such as airflow rates, gain schedules and load split are explicit inputs.",
    ]
    if air_terms_input.source_note:
        notes.append(air_terms_input.source_note)
    return DerivedAirBalanceTermsResult(
        known_heat_flow_to_air_w=known_w,
        additional_air_temperature_coefficient_w_k=coefficient_w_k,
        air_capacity_heat_flow_w=air_terms_input.air_capacity_heat_flow_w,
        components=components,
        notes=notes,
    )


def derived_air_balance_terms_to_air_balance_input_c(derived_terms: DerivedAirBalanceTermsResult) -> AirBalanceInput:
    """
    Summary:
        Convert derived Formula (3) air terms to the AirBalanceInput structure used by the Formula (10) coefficient builder.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2 and 6.4.4
        Annex: None
        Equation/Table: Formula (3) and Formula (10)
        Audit ID: EQ-52017-003; EQ-52017-010
        Normative status: project implementation adapter for normative equations

    Mathematical form:
        DerivedAirBalanceTermsResult -> AirBalanceInput(Phi_known, a_air, Phi_capacity)

    Parameters:
        derived_terms:
            Type: DerivedAirBalanceTermsResult
            Unit: dimensionless
            Meaning: Derived known and linear air terms.
            Valid range: Valid result object.
            Source: standard_core.air_balance_terms.build_derived_air_balance_terms_c

    Returns:
        Type: AirBalanceInput
        Unit: dimensionless
        Meaning: Air-balance row input for standard_core.coefficient_builder.

    Assumptions:
        - The derived terms have already been validated.
        - No additional air-side terms are inserted silently.

    Sign convention:
        - Preserves positive-to-air known heat-flow convention and coefficient sign from the derived terms.

    Unit convention:
        - W and W/K are passed through unchanged.

    Applicability:
        - Use where Formula (3) air terms have been derived separately from the surface-air matrix builder.

    Limitations:
        - Does not add surface radiative terms or calculate load-control solvers.

    Raises:
        ValueError: If derived_terms contains non-finite numeric values.

    Examples:
        >>> d = DerivedAirBalanceTermsResult(10.0, -2.0, 0.0, {}, [])
        >>> derived_air_balance_terms_to_air_balance_input_c(d).additional_air_temperature_coefficient_w_k
        -2.0

    Tests:
        Unit tests:
            - tests/test_air_balance_terms.py::test_convert_derived_terms_to_air_balance_input
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not _finite(derived_terms.known_heat_flow_to_air_w):
        raise ValueError("known_heat_flow_to_air_w must be finite.")
    if not _finite(derived_terms.additional_air_temperature_coefficient_w_k):
        raise ValueError("additional_air_temperature_coefficient_w_k must be finite.")
    if not _finite(derived_terms.air_capacity_heat_flow_w):
        raise ValueError("air_capacity_heat_flow_w must be finite.")
    return AirBalanceInput(
        known_heat_flow_to_air_w=derived_terms.known_heat_flow_to_air_w,
        additional_air_temperature_coefficient_w_k=derived_terms.additional_air_temperature_coefficient_w_k,
        air_capacity_heat_flow_w=derived_terms.air_capacity_heat_flow_w,
        source_note="Derived by standard_core.air_balance_terms from Formula (3) component terms.",
    )


def build_surface_air_system_with_derived_air_balance_terms_c(surface_inputs: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...], air_terms_input: DerivedAirBalanceTermsInput, solve: bool = True) -> SurfaceAirDerivedAirTermsBuildResult:
    """
    Summary:
        Build and optionally solve a Formula (10) surface-air system after deriving Formula (3) internal-air terms.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2, 6.4.4, 6.4.5.3, 6.4.5.6, 6.4.5.7 and 6.4.5.8
        Annex: None
        Equation/Table: Formulae (3), (10), (17), (18) and (32)
        Audit ID: EQ-52017-003; EQ-52017-010; EQ-52017-017; EQ-52017-018; EQ-52017-032
        Normative status: normative equations with explicit implementation assembly

    Mathematical form:
        derive air terms -> build Formula (3) air row -> assemble Formula (10) -> optional solve

    Parameters:
        surface_inputs:
            Type: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...]
            Unit: dimensionless
            Meaning: Internal surface balance rows for the current time step.
            Valid range: Non-empty sequence with contiguous one-based surface indices.
            Source: geometry and upstream surface-term builders
        air_terms_input:
            Type: DerivedAirBalanceTermsInput
            Unit: dimensionless
            Meaning: Inputs for derived Formula (3) air terms.
            Valid range: Validated dataclass instance.
            Source: user input, schedules, ventilation preprocessing or application standard
        solve:
            Type: bool
            Unit: dimensionless
            Meaning: Whether to solve the assembled Formula (10) system immediately.
            Valid range: True or False.
            Source: runner/user configuration

    Returns:
        Type: SurfaceAirDerivedAirTermsBuildResult
        Unit: dimensionless
        Meaning: Derived air-term details, AirBalanceInput, and assembled/solved surface-air system.

    Assumptions:
        - Surface rows already contain their non-air-side terms for the time step.
        - The derived air terms are suitable for one linear Formula (10) solve.

    Sign convention:
        - Preserves Formula (3) positive-to-internal-air convention and Formula (10) Pi*theta = Gamma convention.

    Unit convention:
        - Heat flows are W, heat-transfer coefficients are W/K, and temperatures are degC.

    Applicability:
        - Use for auditable assembly of a single-zone, one-time-step surface-air balance with derived air-side terms.

    Limitations:
        - Does not compute schedules, airflow, load control, solar geometry, radiative surface distribution, ground coupling or multi-zone coupling.

    Raises:
        ValueError: If inputs are invalid or the assembled system cannot be solved when solve=True.

    Examples:
        >>> surfaces = [InternalSurfaceBalanceInput(1, 10.0, 2.0)]
        >>> terms = DerivedAirBalanceTermsInput(ventilation_terms=[VentilationAirTermInput(1000.0, 1.0, 0.05, 20.0)])
        >>> result = build_surface_air_system_with_derived_air_balance_terms_c(surfaces, terms, solve=False)
        >>> result.derived_air_terms.additional_air_temperature_coefficient_w_k
        -50.0

    Tests:
        Unit tests:
            - tests/test_air_balance_terms.py::test_build_surface_air_system_with_derived_air_balance_terms_solves
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    derived_terms = build_derived_air_balance_terms_c(air_terms_input)
    air_balance_input = derived_air_balance_terms_to_air_balance_input_c(derived_terms)
    surface_air_result = build_and_optionally_solve_surface_air_global_balance_c(surface_inputs, air_balance_input, solve)
    return SurfaceAirDerivedAirTermsBuildResult(
        derived_air_terms=derived_terms,
        derived_air_balance_input=air_balance_input,
        surface_air_result=surface_air_result,
        notes=["Derived Formula (3) air terms were passed to the Formula (10) surface-air coefficient builder."],
    )


def surface_air_derived_air_terms_build_result_to_dict(result: SurfaceAirDerivedAirTermsBuildResult) -> dict[str, Any]:
    """
    Summary:
        Convert a derived-air-terms surface-air build result to a JSON-serializable dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement with Formula (3) and Formula (10) assembly output
        Audit ID: CL-52017-026; EQ-52017-003; EQ-52017-010
        Normative status: normative report requirement with project serialization

    Mathematical form:
        SurfaceAirDerivedAirTermsBuildResult -> dict(derived_air_terms, derived_air_balance_input, surface_air_result)

    Parameters:
        result:
            Type: SurfaceAirDerivedAirTermsBuildResult
            Unit: dimensionless
            Meaning: Build result from build_surface_air_system_with_derived_air_balance_terms_c.
            Valid range: Valid result object.
            Source: runner or tests

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-serializable representation of derived terms and assembled system.

    Assumptions:
        - The result was produced by this package and contains JSON-compatible scalar values.

    Sign convention:
        - Preserves the sign convention encoded in the derived terms and assembled system.

    Unit convention:
        - W, W/K and degC values are serialized without conversion.

    Applicability:
        - Use in runners and reports for v0.12 derived air-term builder cases.

    Limitations:
        - Does not add interpretive post-processing beyond serialization.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> surfaces = [InternalSurfaceBalanceInput(1, 10.0, 2.0)]
        >>> terms = DerivedAirBalanceTermsInput()
        >>> payload = surface_air_derived_air_terms_build_result_to_dict(build_surface_air_system_with_derived_air_balance_terms_c(surfaces, terms, False))
        >>> 'derived_air_terms' in payload
        True

    Tests:
        Unit tests:
            - tests/test_air_balance_terms.py::test_surface_air_derived_air_terms_build_result_to_dict
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return {
        "derived_air_terms": derived_air_balance_terms_result_to_dict(result.derived_air_terms),
        "derived_air_balance_input": {
            "known_heat_flow_to_air_w": result.derived_air_balance_input.known_heat_flow_to_air_w,
            "additional_air_temperature_coefficient_w_k": result.derived_air_balance_input.additional_air_temperature_coefficient_w_k,
            "air_capacity_heat_flow_w": result.derived_air_balance_input.air_capacity_heat_flow_w,
            "source_note": result.derived_air_balance_input.source_note,
        },
        "surface_air_result": surface_air_build_result_to_dict(result.surface_air_result),
        "notes": list(result.notes),
    }


def derived_air_balance_terms_result_to_dict(result: DerivedAirBalanceTermsResult) -> dict[str, Any]:
    """
    Summary:
        Convert derived Formula (3) air terms to a JSON-serializable dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement with Formula (3) derived terms
        Audit ID: CL-52017-026; EQ-52017-003
        Normative status: normative report requirement with project serialization

    Mathematical form:
        DerivedAirBalanceTermsResult -> dict

    Parameters:
        result:
            Type: DerivedAirBalanceTermsResult
            Unit: dimensionless
            Meaning: Derived Formula (3) terms.
            Valid range: Valid result object.
            Source: standard_core.air_balance_terms.build_derived_air_balance_terms_c

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-serializable aggregate and component values.

    Assumptions:
        - Component payloads are already JSON-serializable.

    Sign convention:
        - Preserves positive-to-internal-air sign convention.

    Unit convention:
        - W and W/K values are serialized without conversion.

    Applicability:
        - Use in reports, runner output and tests.

    Limitations:
        - Does not validate external reference data.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> d = DerivedAirBalanceTermsResult(1.0, -2.0, 0.0, {}, [])
        >>> derived_air_balance_terms_result_to_dict(d)['additional_air_temperature_coefficient_w_k']
        -2.0

    Tests:
        Unit tests:
            - tests/test_air_balance_terms.py::test_build_derived_air_balance_terms_aggregates_components
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return {
        "known_heat_flow_to_air_w": result.known_heat_flow_to_air_w,
        "additional_air_temperature_coefficient_w_k": result.additional_air_temperature_coefficient_w_k,
        "air_capacity_heat_flow_w": result.air_capacity_heat_flow_w,
        "components": result.components,
        "notes": list(result.notes),
    }


def _linear_result_to_dict(result: AirLinearTermResult) -> dict[str, Any]:
    return {
        "known_heat_flow_to_air_w": result.known_heat_flow_to_air_w,
        "air_temperature_coefficient_w_k": result.air_temperature_coefficient_w_k,
        "heat_flow_at_reference_w": result.heat_flow_at_reference_w,
        "source_audit_id": result.source_audit_id,
        "notes": list(result.notes),
    }


def _validate_ventilation_input(ventilation_input: VentilationAirTermInput) -> None:
    if not _finite(ventilation_input.air_specific_heat_j_kgk) or ventilation_input.air_specific_heat_j_kgk <= 0.0:
        raise ValueError("air_specific_heat_j_kgk must be finite and positive.")
    if not _finite(ventilation_input.dry_air_density_kg_m3) or ventilation_input.dry_air_density_kg_m3 <= 0.0:
        raise ValueError("dry_air_density_kg_m3 must be finite and positive.")
    if not _finite(ventilation_input.volume_air_flow_rate_m3_s) or ventilation_input.volume_air_flow_rate_m3_s < 0.0:
        raise ValueError("volume_air_flow_rate_m3_s must be finite and non-negative.")
    if not _finite(ventilation_input.supply_air_temperature_c):
        raise ValueError("supply_air_temperature_c must be finite.")
    if ventilation_input.reference_internal_air_temperature_c is not None and not _finite(ventilation_input.reference_internal_air_temperature_c):
        raise ValueError("reference_internal_air_temperature_c must be finite if provided.")


def _validate_thermal_bridge_input(thermal_bridge_input: ThermalBridgeAirTermInput) -> None:
    if len(thermal_bridge_input.linear_bridge_lengths_m) != len(thermal_bridge_input.linear_thermal_transmittances_w_mk):
        raise ValueError("linear bridge length and transmittance lists must have the same length.")
    if any((not _finite(value) or value < 0.0) for value in thermal_bridge_input.linear_bridge_lengths_m):
        raise ValueError("linear bridge lengths must be finite and non-negative.")
    if any(not _finite(value) for value in thermal_bridge_input.linear_thermal_transmittances_w_mk):
        raise ValueError("linear thermal transmittances must be finite.")
    if any(not _finite(value) for value in thermal_bridge_input.point_thermal_transmittances_w_k):
        raise ValueError("point thermal transmittances must be finite.")
    if not _finite(thermal_bridge_input.external_air_temperature_c):
        raise ValueError("external_air_temperature_c must be finite.")
    if thermal_bridge_input.reference_internal_air_temperature_c is not None and not _finite(thermal_bridge_input.reference_internal_air_temperature_c):
        raise ValueError("reference_internal_air_temperature_c must be finite if provided.")


def _validate_load_input(load_input: PrescribedSensibleLoadInput) -> None:
    if not _finite(load_input.total_sensible_load_w):
        raise ValueError("total_sensible_load_w must be finite.")
    if not _finite(load_input.convective_fraction) or load_input.convective_fraction < 0.0 or load_input.convective_fraction > 1.0:
        raise ValueError("convective_fraction must be within [0, 1].")


def _validate_derived_input(air_terms_input: DerivedAirBalanceTermsInput) -> None:
    if not _finite(air_terms_input.convective_internal_gain_w):
        raise ValueError("convective_internal_gain_w must be finite.")
    if not _finite(air_terms_input.solar_to_air_heat_flow_w):
        raise ValueError("solar_to_air_heat_flow_w must be finite.")
    if not _finite(air_terms_input.ventilated_air_layer_heat_flow_w):
        raise ValueError("ventilated_air_layer_heat_flow_w must be finite.")
    if not _finite(air_terms_input.air_capacity_heat_flow_w):
        raise ValueError("air_capacity_heat_flow_w must be finite.")
    for item in air_terms_input.ventilation_terms:
        _validate_ventilation_input(item)
    for item in air_terms_input.thermal_bridge_terms:
        _validate_thermal_bridge_input(item)
    if air_terms_input.prescribed_sensible_load is not None:
        _validate_load_input(air_terms_input.prescribed_sensible_load)


def _finite(value: float) -> bool:
    return isinstance(value, (int, float)) and isfinite(float(value))
