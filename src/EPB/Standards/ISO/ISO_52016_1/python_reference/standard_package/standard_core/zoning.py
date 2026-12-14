"""Traceable zoning and geometrical helper procedures for ISO 52016-1.

v0.3 implements only pre-thermal-balance helper rules from Clause 6.4.2 and
geometry aggregation linked to Clause 6.4.3 and Tables 3/12. It does not solve
thermal coupling, adjacent unconditioned-zone temperature equations, or hourly
or monthly heat balances.
"""

from __future__ import annotations

from dataclasses import dataclass
from typing import Iterable

HIGHLY_VENTILATED_CAPACITY_DM3_S_PER_M2 = 3.0
LARGE_OPENING_AREA_RATIO_M2_PER_M2 = 0.003
SIMILAR_TEMPERATURE_DIFFERENCE_K_EXCLUSIVE = 4.0
SIMILAR_MOISTURE_DIFFERENCE_KG_PER_KG_EXCLUSIVE = 0.2
SIMILAR_DAILY_OPERATION_DIFFERENCE_H_INCLUSIVE = 3.0
GAIN_HETEROGENEITY_SPLIT_FACTOR_EXCLUSIVE = 3.0
GAIN_HETEROGENEITY_AVERAGE_FLOOR_W_M2_EXCLUSIVE = 15.0
HEAT_CAPACITY_CLASS_SPLIT_DIFFERENCE_EXCLUSIVE = 2


@dataclass(frozen=True)
class SpaceGeometryInput:
    """
    Summary:
        Input data structure for elementary-space geometry used in thermal-zone aggregation.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3.3 and 6.4.3
        Table/Equation: Table 12
        Audit ID: ISO52016_TBL_12

    Fields:
        space_id:
            Type: str
            Unit: dimensionless identifier
            Meaning: Local identifier for the elementary space.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        useful_floor_area_m2:
            Type: float
            Unit: m2
            Meaning: Useful floor area per elementary space.
            Required: yes
            Default: none
            Valid range: >= 0.
        air_volume_m3:
            Type: float
            Unit: m3
            Meaning: Air volume per elementary space.
            Required: yes
            Default: none
            Valid range: >= 0.

    Validation:
        - validate_space_geometry_input checks non-empty identifiers and non-negative geometry.
        - tests/test_zoning_geometry.py verifies normal and boundary geometry aggregation.

    Used by:
        - standard_core.zoning.aggregate_thermal_zone_geometry
        - standard_core.zoning.validate_space_geometry_input
    """

    space_id: str
    useful_floor_area_m2: float
    air_volume_m3: float


@dataclass(frozen=True)
class ThermalZoneGeometry:
    """
    Summary:
        Output data structure for geometrical data aggregated per thermal zone.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.1.2 and 6.4.3
        Table/Equation: Table 3
        Audit ID: ISO52016_TBL_3

    Fields:
        thermal_zone_id:
            Type: str
            Unit: dimensionless identifier
            Meaning: Local identifier for the thermal zone.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        space_ids:
            Type: tuple[str, ...]
            Unit: dimensionless identifiers
            Meaning: Elementary spaces included in the thermal zone aggregation.
            Required: yes
            Default: none
            Valid range: One or more space identifiers.
        useful_floor_area_m2:
            Type: float
            Unit: m2
            Meaning: Useful floor area per thermal zone.
            Required: yes
            Default: none
            Valid range: >= 0.
        air_volume_m3:
            Type: float
            Unit: m3
            Meaning: Air volume per thermal zone.
            Required: yes
            Default: none
            Valid range: >= 0.

    Validation:
        - Created only from validated SpaceGeometryInput instances.
        - tests/test_zoning_geometry.py verifies aggregation and zero-boundary behaviour.

    Used by:
        - standard_core.zoning.aggregate_thermal_zone_geometry
    """

    thermal_zone_id: str
    space_ids: tuple[str, ...]
    useful_floor_area_m2: float
    air_volume_m3: float


def validate_space_geometry_input(space: SpaceGeometryInput) -> None:
    """
    Summary:
        Validate one elementary-space geometry input before zoning aggregation.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3.3
        Annex: None
        Equation/Table: Table 12
        Audit ID: ISO52016_TBL_12
        Normative status: normative

    Mathematical form:
        Check Ause_sp >= 0 and Vint_a_sp >= 0.

    Parameters:
        space:
            Type: SpaceGeometryInput
            Unit: mixed fields
            Meaning: Elementary-space geometry record.
            Valid range: non-empty id, area >= 0 m2, volume >= 0 m3.
            Source: user input/schema/local geometry

    Returns:
        Type: None
        Unit: none
        Meaning: Raises if invalid; returns None if valid.

    Assumptions:
        - Geometry values are already expressed in m2 and m3.
        - This function does not decide whether a space belongs inside or outside the thermal envelope.

    Sign convention:
        - Area and volume must be non-negative.

    Unit convention:
        - useful_floor_area_m2 is m2.
        - air_volume_m3 is m3.

    Applicability:
        - Valid for minimal geometry checks before ISO 52016-1 zoning aggregation.

    Limitations:
        - This function does not check building-element geometry from Clause 6.3.4.
        - This function does not validate ISO 52000-1 space-category lists.

    Raises:
        ValueError: If the space id is empty or a geometry value is negative.

    Examples:
        >>> validate_space_geometry_input(SpaceGeometryInput("S1", 10.0, 25.0)) is None
        True

    Tests:
        Unit tests:
            - tests/test_zoning_geometry.py::test_validate_space_geometry_rejects_negative_values
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not isinstance(space.space_id, str) or not space.space_id.strip():
        raise ValueError("space_id must be a non-empty string")
    if float(space.useful_floor_area_m2) < 0.0:
        raise ValueError("useful_floor_area_m2 must be greater than or equal to 0 m2")
    if float(space.air_volume_m3) < 0.0:
        raise ValueError("air_volume_m3 must be greater than or equal to 0 m3")


def aggregate_thermal_zone_geometry(thermal_zone_id: str, spaces: Iterable[SpaceGeometryInput]) -> ThermalZoneGeometry:
    """
    Summary:
        Aggregate elementary-space useful floor area and air volume into one thermal-zone geometry record.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.3
        Annex: None
        Equation/Table: Table 3 and Table 12
        Audit ID: ISO52016_TBL_3 / ISO52016_TBL_12
        Normative status: normative

    Mathematical form:
        Ause_zt = sum(Ause_sp_i); Vint_a_zt = sum(Vint_a_sp_i) for spaces assigned to the zone.

    Parameters:
        thermal_zone_id:
            Type: str
            Unit: dimensionless identifier
            Meaning: Local thermal-zone identifier.
            Valid range: Non-empty string.
            Source: user input/zoning result
        spaces:
            Type: Iterable[SpaceGeometryInput]
            Unit: mixed fields
            Meaning: Elementary-space geometries assigned to the thermal zone.
            Valid range: One or more validated spaces.
            Source: Table 12 geometry input

    Returns:
        Type: ThermalZoneGeometry
        Unit: mixed fields
        Meaning: Table 3 geometry output per thermal zone.

    Assumptions:
        - The caller has already decided which elementary spaces belong to the thermal zone.
        - Geometry is aggregated by direct summation of area and volume.

    Sign convention:
        - Area and volume are non-negative.

    Unit convention:
        - Area is m2.
        - Air volume is m3.

    Applicability:
        - Valid for geometrical output preparation after zoning assignment and before thermal-balance calculation.

    Limitations:
        - This function does not implement ISO 52000-1 weighted recombination rules.
        - This function does not implement thermal coupling between zones.

    Raises:
        ValueError: If thermal_zone_id is empty, no spaces are provided, or any space is invalid.

    Examples:
        >>> aggregate_thermal_zone_geometry("ZT1", [SpaceGeometryInput("S1", 10.0, 25.0)]).air_volume_m3
        25.0

    Tests:
        Unit tests:
            - tests/test_zoning_geometry.py::test_aggregate_thermal_zone_geometry_sums_area_and_volume
            - tests/test_zoning_geometry.py::test_aggregate_thermal_zone_geometry_zero_boundary
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not isinstance(thermal_zone_id, str) or not thermal_zone_id.strip():
        raise ValueError("thermal_zone_id must be a non-empty string")
    spaces_list = list(spaces)
    if not spaces_list:
        raise ValueError("spaces must contain at least one SpaceGeometryInput")
    for space in spaces_list:
        validate_space_geometry_input(space)
    return ThermalZoneGeometry(
        thermal_zone_id=thermal_zone_id,
        space_ids=tuple(space.space_id for space in spaces_list),
        useful_floor_area_m2=sum(float(space.useful_floor_area_m2) for space in spaces_list),
        air_volume_m3=sum(float(space.air_volume_m3) for space in spaces_list),
    )


def is_highly_ventilated_space(permanent_ventilation_capacity_dm3_s: float, useful_floor_area_m2: float) -> bool:
    """
    Summary:
        Check whether a space meets the Clause 6.4.2.2 highly ventilated criterion for always unconditioned spaces.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.2.2
        Annex: None
        Equation/Table: Zoning threshold procedure
        Audit ID: ISO52016_PROC_6422_HIGHLY_VENTILATED_SPACE
        Normative status: normative

    Mathematical form:
        permanent_ventilation_capacity_dm3_s / useful_floor_area_m2 >= 3 dm3/(s*m2).

    Parameters:
        permanent_ventilation_capacity_dm3_s:
            Type: float
            Unit: dm3/s
            Meaning: Permanent ventilation capacity of the space.
            Valid range: >= 0.
            Source: local geometry/ventilation input
        useful_floor_area_m2:
            Type: float
            Unit: m2
            Meaning: Useful floor area of the space.
            Valid range: > 0.
            Source: Table 12 geometry input

    Returns:
        Type: bool
        Unit: dimensionless
        Meaning: True if the space satisfies the highly ventilated criterion.

    Assumptions:
        - Input ventilation capacity is already expressed in dm3/s.
        - The criterion is applied as a threshold check only; no airflow calculation is performed.

    Sign convention:
        - Ventilation capacity and area are non-negative.

    Unit convention:
        - Ventilation capacity is dm3/s, not m3/s.
        - Useful floor area is m2.

    Applicability:
        - Valid for Clause 6.4.2.2 zoning pre-classification of spaces.

    Limitations:
        - This function does not decide all zoning steps; it only checks one threshold.
        - National legal choices can override or constrain zoning decisions and are not applied here.

    Raises:
        ValueError: If useful_floor_area_m2 is not positive or ventilation capacity is negative.

    Examples:
        >>> is_highly_ventilated_space(30.0, 10.0)
        True

    Tests:
        Unit tests:
            - tests/test_zoning_geometry.py::test_highly_ventilated_space_threshold
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    capacity = float(permanent_ventilation_capacity_dm3_s)
    area = float(useful_floor_area_m2)
    if capacity < 0.0:
        raise ValueError("permanent_ventilation_capacity_dm3_s must be non-negative")
    if area <= 0.0:
        raise ValueError("useful_floor_area_m2 must be positive for ratio checks")
    return (capacity / area) >= HIGHLY_VENTILATED_CAPACITY_DM3_S_PER_M2


def has_large_opening_to_outdoor(permanent_opening_area_m2: float, useful_floor_area_m2: float) -> bool:
    """
    Summary:
        Check whether a space has a Clause 6.4.2.2 large permanent opening to outdoor air.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.2.2
        Annex: None
        Equation/Table: Zoning threshold procedure
        Audit ID: ISO52016_PROC_6422_LARGE_OPENING_OUTDOOR
        Normative status: normative

    Mathematical form:
        permanent_opening_area_m2 / useful_floor_area_m2 >= 0.003 m2/m2.

    Parameters:
        permanent_opening_area_m2:
            Type: float
            Unit: m2
            Meaning: Total area of permanent openings to outdoor air.
            Valid range: >= 0.
            Source: local geometry input
        useful_floor_area_m2:
            Type: float
            Unit: m2
            Meaning: Useful floor area of the space.
            Valid range: > 0.
            Source: Table 12 geometry input

    Returns:
        Type: bool
        Unit: dimensionless
        Meaning: True if the outdoor opening criterion is met.

    Assumptions:
        - The opening is permanent and to outdoor air.
        - The input opening area is a total area for the space.

    Sign convention:
        - Opening area and useful floor area are non-negative.

    Unit convention:
        - Opening area and floor area are both m2.
        - The threshold ratio is dimensionless m2/m2.

    Applicability:
        - Valid for Clause 6.4.2.2 zoning pre-classification of spaces.

    Limitations:
        - This function does not check openings between indoor spaces; use has_large_opening_between_spaces for that.
        - This function does not apply legal exceptions for specific space types.

    Raises:
        ValueError: If useful_floor_area_m2 is not positive or opening area is negative.

    Examples:
        >>> has_large_opening_to_outdoor(0.03, 10.0)
        True

    Tests:
        Unit tests:
            - tests/test_zoning_geometry.py::test_large_opening_to_outdoor_threshold
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    opening = float(permanent_opening_area_m2)
    area = float(useful_floor_area_m2)
    if opening < 0.0:
        raise ValueError("permanent_opening_area_m2 must be non-negative")
    if area <= 0.0:
        raise ValueError("useful_floor_area_m2 must be positive for ratio checks")
    return (opening / area) >= LARGE_OPENING_AREA_RATIO_M2_PER_M2


def has_large_opening_between_spaces(permanent_opening_area_m2: float, useful_floor_area_m2: float) -> bool:
    """
    Summary:
        Check whether permanent openings between spaces meet the Clause 6.4.2.4 grouping threshold.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.2.4
        Annex: None
        Equation/Table: Zoning threshold procedure
        Audit ID: ISO52016_PROC_6424_LARGE_OPENING_BETWEEN_SPACES
        Normative status: normative

    Mathematical form:
        permanent_opening_area_m2 / useful_floor_area_m2 >= 0.003 m2/m2.

    Parameters:
        permanent_opening_area_m2:
            Type: float
            Unit: m2
            Meaning: Total area of permanent openings from one space to adjacent indoor space or spaces.
            Valid range: >= 0.
            Source: local geometry input
        useful_floor_area_m2:
            Type: float
            Unit: m2
            Meaning: Useful floor area of the considered space.
            Valid range: > 0.
            Source: Table 12 geometry input

    Returns:
        Type: bool
        Unit: dimensionless
        Meaning: True if the spaces should be combined due to the large-opening threshold.

    Assumptions:
        - The openings are permanent or doors likely to remain open frequently.
        - The function checks only the numerical opening-area criterion.

    Sign convention:
        - Opening area and useful floor area are non-negative.

    Unit convention:
        - Opening area and floor area are both m2.
        - The threshold ratio is dimensionless m2/m2.

    Applicability:
        - Valid for Clause 6.4.2.4 zoning grouping checks.

    Limitations:
        - This function does not select the most stringent thermal conditions if spaces are combined.
        - This function does not perform graph-based grouping of multiple spaces.

    Raises:
        ValueError: If useful_floor_area_m2 is not positive or opening area is negative.

    Examples:
        >>> has_large_opening_between_spaces(0.03, 10.0)
        True

    Tests:
        Unit tests:
            - tests/test_zoning_geometry.py::test_large_opening_between_spaces_threshold
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return has_large_opening_to_outdoor(permanent_opening_area_m2, useful_floor_area_m2)


def are_thermal_conditions_similar(
    temperature_setting_difference_k: float,
    moisture_content_setting_difference_kg_per_kg: float = 0.0,
    daily_operation_period_difference_h: float = 0.0,
) -> bool:
    """
    Summary:
        Check the Clause 6.4.2.6 numerical criteria for similar thermal conditions of use.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.2.6
        Annex: None
        Equation/Table: Zoning threshold procedure
        Audit ID: ISO52016_PROC_6426_SIMILAR_THERMAL_CONDITIONS
        Normative status: normative

    Mathematical form:
        similar = temperature_difference < 4 K and moisture_difference < 0.2 kg/kg and operation_difference <= 3 h.

    Parameters:
        temperature_setting_difference_k:
            Type: float
            Unit: K
            Meaning: Difference in relevant heating/cooling temperature settings between adjacent zones.
            Valid range: >= 0.
            Source: conditions-of-use input
        moisture_content_setting_difference_kg_per_kg:
            Type: float
            Unit: kg/kg dry air
            Meaning: Difference in minimum/maximum moisture-content settings, if applicable.
            Valid range: >= 0.
            Source: conditions-of-use input
        daily_operation_period_difference_h:
            Type: float
            Unit: h
            Meaning: Difference in daily operation periods between adjacent zones.
            Valid range: >= 0.
            Source: operating-schedule input

    Returns:
        Type: bool
        Unit: dimensionless
        Meaning: True if the numerical similarity criteria are satisfied.

    Assumptions:
        - The caller has reduced the full set of settings to conservative non-negative differences.
        - If moisture control is not applicable, moisture difference can be passed as 0.

    Sign convention:
        - Input differences are absolute non-negative differences.

    Unit convention:
        - Temperature difference is K.
        - Moisture content difference is kg/kg dry air.
        - Operation difference is hours.

    Applicability:
        - Valid for one numerical check within Clause 6.4.2.6 grouping logic.

    Limitations:
        - This function does not perform weighted averaging of grouped thermal conditions.
        - This function does not evaluate weekend-operation incompatibilities beyond the supplied hour difference.

    Raises:
        ValueError: If any supplied difference is negative.

    Examples:
        >>> are_thermal_conditions_similar(3.9, 0.1, 3.0)
        True

    Tests:
        Unit tests:
            - tests/test_zoning_geometry.py::test_thermal_conditions_similarity_thresholds
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    temp = float(temperature_setting_difference_k)
    moisture = float(moisture_content_setting_difference_kg_per_kg)
    operation = float(daily_operation_period_difference_h)
    if temp < 0.0 or moisture < 0.0 or operation < 0.0:
        raise ValueError("thermal condition differences must be non-negative")
    return (
        temp < SIMILAR_TEMPERATURE_DIFFERENCE_K_EXCLUSIVE
        and moisture < SIMILAR_MOISTURE_DIFFERENCE_KG_PER_KG_EXCLUSIVE
        and operation <= SIMILAR_DAILY_OPERATION_DIFFERENCE_H_INCLUSIVE
    )


def should_split_for_gain_heterogeneity(
    section_gain_a_w_m2: float,
    section_gain_b_w_m2: float,
) -> bool:
    """
    Summary:
        Check the Clause 6.4.2.8 gain-heterogeneity split criterion for two sections of a thermal zone.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.2.8
        Annex: None
        Equation/Table: Zoning threshold procedure
        Audit ID: ISO52016_PROC_6428_GAIN_HETEROGENEITY_SPLIT
        Normative status: normative

    Mathematical form:
        Split if max(gain_a, gain_b) / min(gain_a, gain_b) > 3, except when the average gain is below 15 W/m2.

    Parameters:
        section_gain_a_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Estimated monthly mean internal plus solar gains for one section.
            Valid range: >= 0.
            Source: rough zoning estimate
        section_gain_b_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Estimated monthly mean internal plus solar gains for another section.
            Valid range: >= 0.
            Source: rough zoning estimate

    Returns:
        Type: bool
        Unit: dimensionless
        Meaning: True if the zone should be split by the gain-heterogeneity criterion.

    Assumptions:
        - Each section considered covers at least the area fraction required by the standard; this is not checked here.
        - Inputs are rough estimates, as the standard discourages detailed pre-calculation for this zoning check.

    Sign convention:
        - Gains are non-negative W/m2 values for this simplified criterion helper.

    Unit convention:
        - Section gains are W/m2.
        - The heterogeneity factor is dimensionless.

    Applicability:
        - Valid for Clause 6.4.2.8 zoning split checks for gain heterogeneity.

    Limitations:
        - This function does not calculate internal or solar gains.
        - This function does not check all other cooling-related split criteria.

    Raises:
        ValueError: If either gain estimate is negative.

    Examples:
        >>> should_split_for_gain_heterogeneity(20.0, 70.0)
        True

    Tests:
        Unit tests:
            - tests/test_zoning_geometry.py::test_gain_heterogeneity_split_thresholds
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    gain_a = float(section_gain_a_w_m2)
    gain_b = float(section_gain_b_w_m2)
    if gain_a < 0.0 or gain_b < 0.0:
        raise ValueError("section gains must be non-negative")
    average_gain = (gain_a + gain_b) / 2.0
    if average_gain < GAIN_HETEROGENEITY_AVERAGE_FLOOR_W_M2_EXCLUSIVE:
        return False
    lower = min(gain_a, gain_b)
    upper = max(gain_a, gain_b)
    if lower == 0.0:
        return upper > 0.0
    return (upper / lower) > GAIN_HETEROGENEITY_SPLIT_FACTOR_EXCLUSIVE


def should_split_for_heat_capacity_class_difference(class_difference: int, cooling_or_temperature_calculation_involved: bool) -> bool:
    """
    Summary:
        Check the Clause 6.4.2.8 cooling-related split criterion for heat-capacity class difference.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.2.8
        Annex: None
        Equation/Table: Zoning threshold procedure
        Audit ID: ISO52016_PROC_6428_HEAT_CAPACITY_CLASS_SPLIT
        Normative status: normative

    Mathematical form:
        Split if cooling_or_temperature_calculation_involved is true and class_difference > 2.

    Parameters:
        class_difference:
            Type: int
            Unit: number of classes
            Meaning: Difference between internal effective heat-capacity classes or area-weighted construction-capacity classes.
            Valid range: >= 0.
            Source: rough zoning estimate based on class assignment
        cooling_or_temperature_calculation_involved:
            Type: bool
            Unit: dimensionless
            Meaning: Whether cooling needs/loads or indoor-temperature calculation is involved.
            Valid range: True or False.
            Source: calculation-mode selection

    Returns:
        Type: bool
        Unit: dimensionless
        Meaning: True if the zone should be split by heat-capacity class difference.

    Assumptions:
        - Class assignment itself is performed elsewhere and is not inferred here.
        - The class difference is already an absolute non-negative integer.

    Sign convention:
        - class_difference is non-negative.

    Unit convention:
        - class_difference is a count of classes.
        - The calculation mode flag is dimensionless.

    Applicability:
        - Valid for the Clause 6.4.2.8 cooling/temperature zoning pre-check.

    Limitations:
        - Table 21 heat-capacity class definitions are not implemented in v0.3.
        - This function does not check gain heterogeneity or solar-related criteria.

    Raises:
        ValueError: If class_difference is negative.

    Examples:
        >>> should_split_for_heat_capacity_class_difference(3, True)
        True

    Tests:
        Unit tests:
            - tests/test_zoning_geometry.py::test_heat_capacity_class_split_threshold
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if int(class_difference) < 0:
        raise ValueError("class_difference must be non-negative")
    return bool(cooling_or_temperature_calculation_involved) and int(class_difference) > HEAT_CAPACITY_CLASS_SPLIT_DIFFERENCE_EXCLUSIVE


__all__ = [
    "SpaceGeometryInput",
    "ThermalZoneGeometry",
    "aggregate_thermal_zone_geometry",
    "are_thermal_conditions_similar",
    "has_large_opening_between_spaces",
    "has_large_opening_to_outdoor",
    "is_highly_ventilated_space",
    "should_split_for_gain_heterogeneity",
    "should_split_for_heat_capacity_class_difference",
    "validate_space_geometry_input",
]
