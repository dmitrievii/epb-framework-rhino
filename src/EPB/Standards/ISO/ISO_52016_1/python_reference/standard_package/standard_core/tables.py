"""Traceable table-data access for ISO 52016-1.

v0.3 implements selected tabular data required before thermal calculation:
Table 3 geometrical zone outputs, Table 11 assessed-object/application input
identifiers, Table 12 geometrical input data, and Table 20 constants/physical
input data. No heating, cooling, moisture, or hourly/monthly thermal-balance
solver is implemented in this module.
"""

from __future__ import annotations

from dataclasses import dataclass


@dataclass(frozen=True)
class PhysicalConstant:
    """
    Summary:
        Data structure for one Table 20 physical constant or fixed physical datum.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3.6
        Table/Equation: Table 20
        Audit ID: ISO52016_TBL_20

    Fields:
        key:
            Type: str
            Unit: dimensionless identifier
            Meaning: Stable package key for the physical datum.
            Required: yes
            Default: none
            Valid range: Known keys exposed by list_physical_constants.
        symbol:
            Type: str
            Unit: standard notation
            Meaning: Symbol used by the standard for the physical datum.
            Required: yes
            Default: none
            Valid range: Short symbolic identifier.
        value:
            Type: float
            Unit: as given in unit
            Meaning: Numerical value of the physical datum.
            Required: yes
            Default: none
            Valid range: Constant-specific non-negative value.
        unit:
            Type: str
            Unit: text
            Meaning: Physical unit of value.
            Required: yes
            Default: none
            Valid range: Unit string copied in normalized ASCII form.
        description:
            Type: str
            Unit: text
            Meaning: Short description of the physical datum.
            Required: yes
            Default: none
            Valid range: Non-empty text.
        audit_id:
            Type: str
            Unit: audit identifier
            Meaning: Traceability identifier for the implemented table row.
            Required: yes
            Default: ISO52016_TBL_20
            Valid range: Existing audit_inventory/table_inventory.csv audit_id.

    Validation:
        - Values are fixed package data and are checked by tests/test_tables.py.
        - The dataclass is immutable to prevent accidental runtime mutation.

    Used by:
        - standard_core.tables.get_physical_constant
        - standard_core.tables.list_physical_constants
    """

    key: str
    symbol: str
    value: float
    unit: str
    description: str
    audit_id: str = "ISO52016_TBL_20"


@dataclass(frozen=True)
class TableDataDefinition:
    """
    Summary:
        Data structure for one implemented ISO 52016-1 table input or output definition.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.1.2, 6.3.2, or 6.3.3
        Table/Equation: Table 3, Table 11, or Table 12
        Audit ID: ISO52016_TBL_3 / ISO52016_TBL_11 / ISO52016_TBL_12

    Fields:
        key:
            Type: str
            Unit: dimensionless identifier
            Meaning: Stable package key for the data field.
            Required: yes
            Default: none
            Valid range: Known field keys exposed by table-access functions.
        symbol:
            Type: str
            Unit: standard notation or n/a
            Meaning: Symbol or identifier associated with the field.
            Required: yes
            Default: none
            Valid range: Short symbolic identifier or n/a.
        unit:
            Type: str
            Unit: text
            Meaning: Physical unit or n/a.
            Required: yes
            Default: none
            Valid range: Unit string in normalized ASCII form.
        description:
            Type: str
            Unit: text
            Meaning: Short description of the field.
            Required: yes
            Default: none
            Valid range: Non-empty text.
        audit_id:
            Type: str
            Unit: audit identifier
            Meaning: Traceability identifier for the implemented table.
            Required: yes
            Default: none
            Valid range: Existing audit_inventory/table_inventory.csv audit_id.
        clause:
            Type: str
            Unit: standard clause identifier
            Meaning: ISO 52016-1 clause where the data field is specified.
            Required: yes
            Default: none
            Valid range: 6.1.2, 6.3.2, or 6.3.3 for v0.3.
        table_number:
            Type: str
            Unit: table identifier
            Meaning: Table number in ISO 52016-1.
            Required: yes
            Default: none
            Valid range: 3, 11, or 12 for v0.3.

    Validation:
        - Implemented field definitions are checked by tests/test_tables.py.
        - The dataclass is immutable to prevent accidental runtime mutation.

    Used by:
        - standard_core.tables.get_assessed_object_general_data_fields
        - standard_core.tables.get_geometrical_input_fields
        - standard_core.tables.get_geometrical_output_fields
    """

    key: str
    symbol: str
    unit: str
    description: str
    audit_id: str
    clause: str
    table_number: str


_TABLE20_CONSTANTS: dict[str, PhysicalConstant] = {
    "atmospheric_pressure_pa": PhysicalConstant("atmospheric_pressure_pa", "p_atm", 101_325.0, "Pa", "Atmospheric pressure."),
    "specific_heat_air_j_kgk": PhysicalConstant("specific_heat_air_j_kgk", "c_a", 1_006.0, "J/(kg*K)", "Specific heat of air at constant pressure."),
    "air_density_20c_sea_level_kg_m3": PhysicalConstant("air_density_20c_sea_level_kg_m3", "rho_a", 1.204, "kg/m3", "Air density at 20 °C at sea level before altitude adjustment."),
    "latent_heat_vaporization_water_j_kg": PhysicalConstant("latent_heat_vaporization_water_j_kg", "h_we", 2_466_000.0, "J/kg", "Latent heat of vaporization of water."),
    "stefan_boltzmann_constant_w_m2k4": PhysicalConstant("stefan_boltzmann_constant_w_m2k4", "sigma", 5.67e-8, "W/(m2*K4)", "Stefan-Boltzmann constant."),
}

_MONTHLY_SOLAR_DECLINATION_DEG: dict[int, float] = {
    1: -20.8, 2: -13.3, 3: -2.4, 4: 9.5, 5: 18.8, 6: 23.1,
    7: 21.1, 8: 13.3, 9: 2.0, 10: -9.8, 11: -19.1, 12: -23.1,
}

_MONTH_NAME_TO_NUMBER: dict[str, int] = {
    "january": 1, "february": 2, "march": 3, "april": 4, "may": 5, "june": 6,
    "july": 7, "august": 8, "september": 9, "october": 10, "november": 11, "december": 12,
}

_TABLE11_GENERAL_DATA_FIELDS: dict[str, TableDataDefinition] = {
    "object_type": TableDataDefinition("object_type", "EPB_OBJECT_TYPE", "n/a", "Object type for the assessed object.", "ISO52016_TBL_11", "6.3.2", "11"),
    "building_category": TableDataDefinition("building_category", "BLDNGCAT_TYPE", "n/a", "Building category.", "ISO52016_TBL_11", "6.3.2", "11"),
    "space_category": TableDataDefinition("space_category", "SPACECAT_TYPE", "n/a", "Space category for each space or group of spaces if different from building category.", "ISO52016_TBL_11", "6.3.2", "11"),
    "application_type": TableDataDefinition("application_type", "EPB_APPLIC_TYPE", "n/a", "Application type.", "ISO52016_TBL_11", "6.3.2", "11"),
    "assessment_type": TableDataDefinition("assessment_type", "EPB_ASSESS_TYPE", "n/a", "Assessment type.", "ISO52016_TBL_11", "6.3.2", "11"),
    "calculation_case": TableDataDefinition("calculation_case", "CASE_IDENTIFIER", "n/a", "Calculation case identifier.", "ISO52016_TBL_11", "6.3.2", "11"),
}

_TABLE12_GEOMETRICAL_INPUT_FIELDS: dict[str, TableDataDefinition] = {
    "useful_floor_area_per_elementary_space_m2": TableDataDefinition("useful_floor_area_per_elementary_space_m2", "Ause;sp", "m2", "Useful floor area per elementary space.", "ISO52016_TBL_12", "6.3.3", "12"),
    "air_volume_per_elementary_space_m3": TableDataDefinition("air_volume_per_elementary_space_m3", "Vint;a;sp", "m3", "Air volume per elementary space.", "ISO52016_TBL_12", "6.3.3", "12"),
}

_TABLE3_GEOMETRICAL_OUTPUT_FIELDS: dict[str, TableDataDefinition] = {
    "useful_floor_area_per_thermal_zone_m2": TableDataDefinition("useful_floor_area_per_thermal_zone_m2", "Ause;zt", "m2", "Useful floor area per thermal zone.", "ISO52016_TBL_3", "6.1.2", "3"),
    "air_volume_per_thermal_zone_m3": TableDataDefinition("air_volume_per_thermal_zone_m3", "Vint;a;zt", "m3", "Air volume per thermal zone.", "ISO52016_TBL_3", "6.1.2", "3"),
}


def list_physical_constants() -> dict[str, PhysicalConstant]:
    """
    Summary:
        Return all implemented Table 20 physical constants keyed by stable package identifiers.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3.6
        Annex: None
        Equation/Table: Table 20
        Audit ID: ISO52016_TBL_20
        Normative status: normative

    Mathematical form:
        Data lookup only; no equation is evaluated.

    Parameters:
        None:
            Type: none
            Unit: none
            Meaning: This function has no input parameters.
            Valid range: not applicable
            Source: not applicable

    Returns:
        Type: dict[str, PhysicalConstant]
        Unit: mixed units documented per returned PhysicalConstant.unit
        Meaning: Copy of implemented Table 20 constant data.

    Assumptions:
        - Values are represented as normalized SI numeric values.
        - The source standard PDF is not redistributed in the package.

    Sign convention:
        - Not applicable; physical constants are non-negative scalar data.

    Unit convention:
        - Units are explicit in the PhysicalConstant.unit field.
        - No implicit unit conversion is performed by this function.

    Applicability:
        - Valid for ISO 52016-1 calculations that require fixed constants from Clause 6.3.6 Table 20.

    Limitations:
        - Only selected table data are implemented in v0.3.
        - This function does not expose Annex A/B national-choice default tables.

    Raises:
        None: This function does not raise under normal operation.

    Examples:
        >>> constants = list_physical_constants()
        >>> constants["atmospheric_pressure_pa"].value
        101325.0

    Tests:
        Unit tests:
            - tests/test_tables.py::test_table20_constants_lookup
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return dict(_TABLE20_CONSTANTS)


def get_physical_constant(key: str) -> PhysicalConstant:
    """
    Summary:
        Return one implemented Table 20 physical constant by stable package key.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3.6
        Annex: None
        Equation/Table: Table 20
        Audit ID: ISO52016_TBL_20
        Normative status: normative

    Mathematical form:
        constant = TABLE20_CONSTANTS[key]

    Parameters:
        key:
            Type: str
            Unit: dimensionless identifier
            Meaning: Stable package key of the requested Table 20 datum.
            Valid range: One key returned by list_physical_constants().
            Source: package table data

    Returns:
        Type: PhysicalConstant
        Unit: mixed units documented in returned PhysicalConstant.unit
        Meaning: Table 20 physical datum with value, unit, symbol, and audit id.

    Assumptions:
        - The requested key is a Table 20 datum implemented in v0.3.
        - Table values are stored as SI numeric values where applicable.

    Sign convention:
        - Not applicable; this function returns fixed scalar data.

    Unit convention:
        - The numerical value is expressed in the returned unit field.
        - No implicit unit conversion is performed.

    Applicability:
        - Valid for retrieving constants needed by later ISO 52016-1 calculation functions.

    Limitations:
        - Unknown table keys are rejected rather than guessed.

    Raises:
        KeyError: If key is not implemented in the Table 20 data registry.

    Examples:
        >>> get_physical_constant("specific_heat_air_j_kgk").value
        1006.0

    Tests:
        Unit tests:
            - tests/test_tables.py::test_table20_constants_lookup
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    try:
        return _TABLE20_CONSTANTS[key]
    except KeyError as exc:
        allowed = ", ".join(sorted(_TABLE20_CONSTANTS))
        raise KeyError(f"Unknown ISO 52016-1 Table 20 constant key: {key!r}. Allowed keys: {allowed}") from exc


def get_monthly_solar_declination_deg(month: int | str) -> float:
    """
    Summary:
        Return the Table 20 monthly mean solar declination angle for a calendar month.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3.6
        Annex: None
        Equation/Table: Table 20
        Audit ID: ISO52016_TBL_20
        Normative status: normative

    Mathematical form:
        delta_m = MONTHLY_SOLAR_DECLINATION_DEG[month]

    Parameters:
        month:
            Type: int | str
            Unit: calendar month
            Meaning: Month number 1 to 12, or English month name.
            Valid range: 1 <= month <= 12, or January through December.
            Source: user input/schema/calendar

    Returns:
        Type: float
        Unit: degrees
        Meaning: Monthly mean solar declination angle.

    Assumptions:
        - English month names are accepted as a package convenience and mapped explicitly.
        - Returned values are not interpolated between months.

    Sign convention:
        - Positive and negative values follow the sign of the Table 20 declination data.

    Unit convention:
        - Returned angle is in degrees.
        - No radians conversion is performed.

    Applicability:
        - Valid for monthly-method support functions that need Table 20 monthly mean declination data.

    Limitations:
        - This function does not calculate astronomical declination for arbitrary dates or hours.

    Raises:
        ValueError: If month is outside 1 to 12 or is an unsupported string.
        TypeError: If month is neither int nor str.

    Examples:
        >>> get_monthly_solar_declination_deg(6)
        23.1

    Tests:
        Unit tests:
            - tests/test_tables.py::test_monthly_solar_declination_lookup
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if isinstance(month, str):
        key = month.strip().lower()
        if key not in _MONTH_NAME_TO_NUMBER:
            raise ValueError(f"Unsupported month name: {month!r}")
        month_number = _MONTH_NAME_TO_NUMBER[key]
    elif isinstance(month, int):
        month_number = month
    else:
        raise TypeError("month must be an int month number or an English month name string")
    if month_number not in _MONTHLY_SOLAR_DECLINATION_DEG:
        raise ValueError(f"month must be in 1..12, got {month_number!r}")
    return _MONTHLY_SOLAR_DECLINATION_DEG[month_number]


def air_density_at_altitude_kg_m3(altitude_m: float, sea_level_air_density_kg_m3: float = 1.204) -> float:
    """
    Summary:
        Calculate air density at altitude using the Table 20 altitude-adjustment formula.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3.6
        Annex: None
        Equation/Table: Table 20 footnote b
        Audit ID: ISO52016_EQ_T20_AIR_DENSITY_ALTITUDE
        Normative status: normative

    Mathematical form:
        rho_a = rho_a_sea * (1 - (0.00651 * h_m) / 288) ** 4.255

    Parameters:
        altitude_m:
            Type: float
            Unit: m
            Meaning: Altitude h above sea level.
            Valid range: altitude_m >= 0 and formula base > 0.
            Source: input/schema/local site data
        sea_level_air_density_kg_m3:
            Type: float
            Unit: kg/m3
            Meaning: Sea-level air density used as the formula base value.
            Valid range: > 0
            Source: Table 20 default value unless explicitly overridden

    Returns:
        Type: float
        Unit: kg/m3
        Meaning: Altitude-adjusted air density at 20 °C.

    Assumptions:
        - The air density base value is the Table 20 sea-level value unless explicitly supplied.
        - Altitude is given in metres above sea level.

    Sign convention:
        - Positive altitude_m means height above sea level.
        - Density decreases as positive altitude_m increases within the valid formula domain.

    Unit convention:
        - altitude_m is metres.
        - sea_level_air_density_kg_m3 and return value are kg/m3.
        - No implicit conversion from feet or other units is performed.

    Applicability:
        - Valid only for applying the Clause 6.3.6 Table 20 air-density altitude adjustment.

    Limitations:
        - The function does not adjust density for actual air temperature or humidity.
        - The function is not a general atmospheric model.

    Raises:
        ValueError: If altitude_m is negative, sea_level_air_density_kg_m3 is not positive, or the formula base is not positive.

    Examples:
        >>> round(air_density_at_altitude_kg_m3(0.0), 3)
        1.204

    Tests:
        Unit tests:
            - tests/test_tables.py::test_air_density_altitude_zero_boundary
            - tests/test_tables.py::test_air_density_altitude_normal_value
            - tests/test_tables.py::test_air_density_altitude_unit_sign_convention
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    altitude = float(altitude_m)
    rho_sea = float(sea_level_air_density_kg_m3)
    if altitude < 0.0:
        raise ValueError("altitude_m must be greater than or equal to 0 m")
    if rho_sea <= 0.0:
        raise ValueError("sea_level_air_density_kg_m3 must be positive")
    base = 1.0 - (0.00651 * altitude) / 288.0
    if base <= 0.0:
        raise ValueError("altitude_m is outside the positive-base domain of the Table 20 formula")
    return rho_sea * (base ** 4.255)


def get_assessed_object_general_data_fields() -> dict[str, TableDataDefinition]:
    """
    Summary:
        Return implemented Table 11 general-data identifiers for the assessed object and application.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3.2
        Annex: None
        Equation/Table: Table 11
        Audit ID: ISO52016_TBL_11
        Normative status: normative

    Mathematical form:
        Data lookup only; no equation is evaluated.

    Parameters:
        None:
            Type: none
            Unit: none
            Meaning: This function has no input parameters.
            Valid range: not applicable
            Source: not applicable

    Returns:
        Type: dict[str, TableDataDefinition]
        Unit: mixed metadata units documented in each returned object
        Meaning: Copy of Table 11 general-data field definitions.

    Assumptions:
        - The returned values are identifiers and field metadata, not national option selections.
        - ISO 52000-1 controlled lists are external and are not reproduced or enforced here.

    Sign convention:
        - Not applicable; this function returns identifiers and metadata.

    Unit convention:
        - Table 11 fields use n/a as the unit.
        - No unit conversion is performed.

    Applicability:
        - Valid for building an input schema that captures the assessed-object/application metadata required by Clause 6.3.2.

    Limitations:
        - This function does not validate ISO 52000-1 category lists.
        - This function does not apply national or regional choices.

    Raises:
        None: This function does not raise under normal operation.

    Examples:
        >>> fields = get_assessed_object_general_data_fields()
        >>> fields["object_type"].symbol
        'EPB_OBJECT_TYPE'

    Tests:
        Unit tests:
            - tests/test_tables.py::test_table11_general_data_fields
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return dict(_TABLE11_GENERAL_DATA_FIELDS)


def get_geometrical_input_fields() -> dict[str, TableDataDefinition]:
    """
    Summary:
        Return implemented Table 12 geometrical input field definitions.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3.3
        Annex: None
        Equation/Table: Table 12
        Audit ID: ISO52016_TBL_12
        Normative status: normative

    Mathematical form:
        Data lookup only; no equation is evaluated.

    Parameters:
        None:
            Type: none
            Unit: none
            Meaning: This function has no input parameters.
            Valid range: not applicable
            Source: not applicable

    Returns:
        Type: dict[str, TableDataDefinition]
        Unit: mixed metadata units documented in each returned object
        Meaning: Copy of Table 12 geometrical input field definitions.

    Assumptions:
        - Geometrical data are local input data.
        - Area and volume are non-negative; detailed validation is performed by zoning geometry helpers and schemas.

    Sign convention:
        - Not applicable; area and volume are non-negative scalar input quantities.

    Unit convention:
        - Useful floor area is m2.
        - Air volume is m3.

    Applicability:
        - Valid for minimal geometry input capture before thermal-balance implementation.

    Limitations:
        - Building-element geometry from Clause 6.3.4 is not implemented in this function.
        - This function only exposes elementary-space geometrical data from Table 12.

    Raises:
        None: This function does not raise under normal operation.

    Examples:
        >>> fields = get_geometrical_input_fields()
        >>> fields["air_volume_per_elementary_space_m3"].unit
        'm3'

    Tests:
        Unit tests:
            - tests/test_tables.py::test_table12_geometrical_input_fields
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return dict(_TABLE12_GEOMETRICAL_INPUT_FIELDS)


def get_geometrical_output_fields() -> dict[str, TableDataDefinition]:
    """
    Summary:
        Return implemented Table 3 geometrical output field definitions per thermal zone.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.1.2
        Annex: None
        Equation/Table: Table 3
        Audit ID: ISO52016_TBL_3
        Normative status: normative

    Mathematical form:
        Data lookup only; no equation is evaluated.

    Parameters:
        None:
            Type: none
            Unit: none
            Meaning: This function has no input parameters.
            Valid range: not applicable
            Source: not applicable

    Returns:
        Type: dict[str, TableDataDefinition]
        Unit: mixed metadata units documented in each returned object
        Meaning: Copy of Table 3 geometrical output field definitions.

    Assumptions:
        - Thermal-zone area and air volume are derived from elementary spaces after zoning decisions.
        - Aggregation over spaces is performed by standard_core.zoning.aggregate_thermal_zone_geometry.

    Sign convention:
        - Not applicable; area and volume are non-negative scalar output quantities.

    Unit convention:
        - Useful floor area is m2.
        - Air volume is m3.

    Applicability:
        - Valid for reporting geometrical data per thermal zone before thermal-balance implementation.

    Limitations:
        - This function provides metadata only and does not perform zoning.
        - Weighting and recombination rules from ISO 52000-1 are external and not implemented here.

    Raises:
        None: This function does not raise under normal operation.

    Examples:
        >>> fields = get_geometrical_output_fields()
        >>> fields["useful_floor_area_per_thermal_zone_m2"].symbol
        'Ause;zt'

    Tests:
        Unit tests:
            - tests/test_tables.py::test_table3_geometrical_output_fields
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return dict(_TABLE3_GEOMETRICAL_OUTPUT_FIELDS)


_UNCONDITIONED_ZONE_CHOICE_TABLES: dict[str, dict[str, object]] = {
    "ISO52016_TBL_A_4": {
        "table_number": "A.4",
        "annex": "A",
        "normative_status": "normative",
        "description": "Template for selecting thermally unconditioned-zone type options and optional adjustment-factor default values.",
        "external_zone_default_b_values": "data_sheet_required; range 0..1",
        "internal_zone_type_allowed_choice": "Yes/No data-sheet choice",
        "internal_zone_default_b_values": "optional data_sheet_required; range 0..1",
    },
    "ISO52016_TBL_A_5": {
        "table_number": "A.5",
        "annex": "A",
        "normative_status": "normative",
        "description": "Template for choosing whether a default ventilation contribution may be used for the external construction of a thermally unconditioned zone.",
        "default_allowed_choice": "Yes/No data-sheet choice",
        "ventilation_contribution_factor_range": "0..1",
    },
    "ISO52016_TBL_B_4": {
        "table_number": "B.4",
        "annex": "B",
        "normative_status": "informative",
        "description": "Informative default choice for thermally unconditioned-zone method.",
        "external_zone_default_b_values": "no default values provided",
        "internal_zone_type_allowed": True,
        "internal_zone_default_b_values": "no default values provided",
    },
    "ISO52016_TBL_B_5": {
        "table_number": "B.5",
        "annex": "B",
        "normative_status": "informative",
        "description": "Informative default contribution of ventilation in the external construction of a thermally unconditioned zone.",
        "application": "all applications",
        "default_allowed": True,
        "ventilation_contribution_factor": 0.5,
        "unit": "dimensionless",
    },
}


def get_unconditioned_zone_choice_tables() -> dict[str, dict[str, object]]:
    """
    Summary:
        Return implemented Annex A/B choice-table metadata for adjacent thermally unconditioned zones.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.5
        Annex: Annex A and Annex B
        Equation/Table: Table A.4, Table A.5, Table B.4, and Table B.5
        Audit ID: ISO52016_TBL_A_4 / ISO52016_TBL_A_5 / ISO52016_TBL_B_4 / ISO52016_TBL_B_5
        Normative status: normative template and informative default choice data

    Mathematical form:
        Data lookup only; no equation is evaluated.

    Parameters:
        None:
            Type: none
            Unit: none
            Meaning: This function has no input parameters.
            Valid range: not applicable
            Source: not applicable

    Returns:
        Type: dict[str, dict[str, object]]
        Unit: mixed metadata units documented by keys
        Meaning: Traceable metadata/default-choice data for adjacent thermally unconditioned-zone choices.

    Assumptions:
        - Annex A rows are represented as input-selection templates, not selected national choices.
        - Annex B default data are informative and must be explicitly selected by the caller.

    Sign convention:
        - Not applicable; this function returns metadata and default-choice values.

    Unit convention:
        - The ventilation contribution factor is dimensionless.
        - Adjustment-factor default values, where present, are dimensionless.

    Applicability:
        - Valid for documenting and exposing the Annex A/B choices referenced by Clause 6.4.5.

    Limitations:
        - No national data sheet is supplied.
        - Table B.4 contains no default bztu values; this package therefore cannot invent them.

    Raises:
        None: This function does not raise under normal operation.

    Examples:
        >>> tables = get_unconditioned_zone_choice_tables()
        >>> tables["ISO52016_TBL_B_5"]["ventilation_contribution_factor"]
        0.5

    Tests:
        Unit tests:
            - tests/test_tables.py::test_unconditioned_zone_annex_choice_tables
        Validation cases:
            - none_in_v0_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return {key: dict(value) for key, value in _UNCONDITIONED_ZONE_CHOICE_TABLES.items()}


def get_table_b5_default_ventilation_contribution_factor() -> float:
    """
    Summary:
        Return the informative Table B.5 default ventilation contribution factor for Clause 6.4.5.4.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.5.4
        Annex: Annex B
        Equation/Table: Table B.5
        Audit ID: ISO52016_TBL_B_5
        Normative status: informative default choice

    Mathematical form:
        c_ztu_ve_default = 0.5.

    Parameters:
        None:
            Type: none
            Unit: none
            Meaning: This function has no input parameters.
            Valid range: not applicable
            Source: not applicable

    Returns:
        Type: float
        Unit: dimensionless
        Meaning: Informative default coefficient for ventilation contribution through the external partition.

    Assumptions:
        - The caller has explicitly decided to use the informative Annex B default.
        - The returned value is not a national or legal choice.

    Sign convention:
        - The coefficient is non-negative.

    Unit convention:
        - The returned value is dimensionless.

    Applicability:
        - Valid only as an explicit input to Equation (6) when Annex B informative defaults are accepted.

    Limitations:
        - This function does not select the default automatically in any calculation.
        - It does not replace a national or regional data sheet.

    Raises:
        None: This function does not raise under normal operation.

    Examples:
        >>> get_table_b5_default_ventilation_contribution_factor()
        0.5

    Tests:
        Unit tests:
            - tests/test_tables.py::test_table_b5_default_ventilation_contribution_factor
        Validation cases:
            - none_in_v0_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return float(_UNCONDITIONED_ZONE_CHOICE_TABLES["ISO52016_TBL_B_5"]["ventilation_contribution_factor"])



_MONTHLY_VENTILATION_CHOICE_TABLES: dict[str, dict[str, object]] = {
    "ISO52016_TBL_A_27": {
        "audit_id": "ISO52016_TBL_A_27",
        "annex": "A",
        "table_number": "A.27",
        "title": "Monthly ventilation heat transfer coefficient",
        "method_a": "choice field",
        "method_b": "choice field; only outside CEN area",
        "both_methods": "choice field; only outside CEN area",
        "only_one_yes_per_column": True,
    },
    "ISO52016_TBL_B_27": {
        "audit_id": "ISO52016_TBL_B_27",
        "annex": "B",
        "table_number": "B.27",
        "title": "Monthly ventilation heat transfer coefficient",
        "default_selection": "method_a",
        "method_a": True,
        "method_b": False,
        "both_methods": False,
        "method_b_only_outside_cen_area": True,
    },
    "ISO52016_TBL_A_28": {
        "audit_id": "ISO52016_TBL_A_28",
        "annex": "A",
        "table_number": "A.28",
        "title": "Dynamics correction factor for ventilation",
        "parameter": "f_ve_dyn_k",
        "value_source": "normative template value to be supplied",
    },
    "ISO52016_TBL_B_28": {
        "audit_id": "ISO52016_TBL_B_28",
        "annex": "B",
        "table_number": "B.28",
        "title": "Dynamics correction factor for ventilation",
        "parameter": "f_ve_dyn_k",
        "default_value": 1.0,
    },
}


def get_monthly_ventilation_choice_tables() -> dict[str, dict[str, object]]:
    """
    Summary:
        Return Annex A/B monthly ventilation method-choice and dynamics-factor metadata.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.6.2
        Annex: A and B
        Equation/Table: Tables A.27, A.28, B.27, and B.28
        Audit ID: ISO52016_TBL_A_27 / ISO52016_TBL_A_28 / ISO52016_TBL_B_27 / ISO52016_TBL_B_28
        Normative status: normative template and informative defaults

    Mathematical form:
        Data lookup only; no thermal equation is evaluated.

    Parameters:
        None:
            Type: none
            Unit: none
            Meaning: This function has no input parameters.
            Valid range: not applicable
            Source: not applicable

    Returns:
        Type: dict[str, dict[str, object]]
        Unit: mixed metadata
        Meaning: Monthly ventilation method-choice and dynamics-correction metadata.

    Assumptions:
        - Annex B default choices are exposed only as data.
        - National or regional data sheets may override Annex B defaults.

    Sign convention:
        - Not applicable; this function returns metadata.

    Unit convention:
        - Method choices are dimensionless text/boolean metadata.
        - The dynamics correction factor is dimensionless.

    Applicability:
        - Valid for documenting and explicitly selecting Clause 6.6.6 Method A/B and f_ve_dyn values.

    Limitations:
        - This function does not apply defaults automatically.
        - Method B is not implemented by the package because it references external procedures.

    Raises:
        None: This function does not raise under normal operation.

    Examples:
        >>> get_monthly_ventilation_choice_tables()["ISO52016_TBL_B_27"]["default_selection"]
        'method_a'

    Tests:
        Unit tests:
            - tests/test_monthly_ventilation.py::test_monthly_ventilation_choice_tables
        Validation cases:
            - none_in_v0_10

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return {key: dict(value) for key, value in _MONTHLY_VENTILATION_CHOICE_TABLES.items()}


def get_table_b27_default_monthly_ventilation_method() -> str:
    """
    Summary:
        Return the informative Table B.27 default method for the monthly ventilation heat-transfer coefficient.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.6.2
        Annex: B
        Equation/Table: Table B.27
        Audit ID: ISO52016_TBL_B_27
        Normative status: informative default value

    Mathematical form:
        Data lookup only; returns Method A as the default selection.

    Parameters:
        None:
            Type: none
            Unit: none
            Meaning: This function has no input parameters.
            Valid range: not applicable
            Source: not applicable

    Returns:
        Type: str
        Unit: dimensionless method identifier
        Meaning: Default monthly ventilation method identifier.

    Assumptions:
        - The caller explicitly requests the informative Annex B default.
        - National or regional data sheets may override the default.

    Sign convention:
        - Not applicable; this function returns a method identifier.

    Unit convention:
        - Returned value is dimensionless text.

    Applicability:
        - Valid for explicit selection of the Annex B.27 informative default.

    Limitations:
        - This function does not apply the default automatically in calculations.
        - Method B remains external-reference-required in this package.

    Raises:
        None: This function does not raise under normal operation.

    Examples:
        >>> get_table_b27_default_monthly_ventilation_method()
        'method_a'

    Tests:
        Unit tests:
            - tests/test_monthly_ventilation.py::test_monthly_ventilation_choice_tables
        Validation cases:
            - none_in_v0_10

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return str(_MONTHLY_VENTILATION_CHOICE_TABLES["ISO52016_TBL_B_27"]["default_selection"])


def get_table_b28_default_ventilation_dynamics_factor() -> float:
    """
    Summary:
        Return the informative Table B.28 default dynamics correction factor for monthly mean air flow.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.6.2
        Annex: B
        Equation/Table: Table B.28
        Audit ID: ISO52016_TBL_B_28
        Normative status: informative default value

    Mathematical form:
        Data lookup only; f_ve_dyn_k = 1.0 for the Annex B informative default.

    Parameters:
        None:
            Type: none
            Unit: none
            Meaning: This function has no input parameters.
            Valid range: not applicable
            Source: not applicable

    Returns:
        Type: float
        Unit: dimensionless
        Meaning: Default ventilation dynamics correction factor.

    Assumptions:
        - The caller explicitly requests the informative Annex B default.
        - National or regional data sheets may override the default.

    Sign convention:
        - Not applicable; this function returns a dimensionless factor.

    Unit convention:
        - Returned value is dimensionless.

    Applicability:
        - Valid for explicit selection of the Annex B.28 informative default.

    Limitations:
        - This function does not apply the default automatically in calculations.
        - It does not derive dynamic correction factors from hourly schedules.

    Raises:
        None: This function does not raise under normal operation.

    Examples:
        >>> get_table_b28_default_ventilation_dynamics_factor()
        1.0

    Tests:
        Unit tests:
            - tests/test_monthly_ventilation.py::test_monthly_ventilation_choice_tables
        Validation cases:
            - none_in_v0_10

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return float(_MONTHLY_VENTILATION_CHOICE_TABLES["ISO52016_TBL_B_28"]["default_value"])


__all__ = [
    "PhysicalConstant",
    "TableDataDefinition",
    "air_density_at_altitude_kg_m3",
    "get_assessed_object_general_data_fields",
    "get_geometrical_input_fields",
    "get_geometrical_output_fields",
    "get_monthly_solar_declination_deg",
    "get_table_b5_default_ventilation_contribution_factor",
    "get_unconditioned_zone_choice_tables",
    "get_physical_constant",
    "list_physical_constants",
]


_SPATIAL_TEMPERATURE_AVERAGING_CHOICE_TABLES: dict[str, dict[str, object]] = {
    "ISO52016_TBL_A_6": {
        "audit_id": "ISO52016_TBL_A_6",
        "table_number": "A.6",
        "clause": "Annex A / 6.4.6",
        "normative_status": "normative template",
        "description": "Template for choosing whether and how spatial temperature averaging in residential buildings is applied.",
        "formula_application_choice": "Yes/No",
        "option_a_same_heating_setpoint_choice": "Yes/No if formula is not applied",
        "option_c_uncoupled_zones_choice": "Yes/No if formula is not applied",
        "option_d_coupled_zones_choice": "Yes/No if formula is not applied",
        "only_one_yes_possible": True,
        "fmod_t_valid_range": [0.0, 1.0],
        "fmod_sp_valid_range": [0.0, 1.0],
        "h_int_spec_valid_range_w_m2k": [0.0, "infinity"],
    },
    "ISO52016_TBL_B_6": {
        "audit_id": "ISO52016_TBL_B_6",
        "table_number": "B.6",
        "clause": "Annex B / 6.4.6",
        "normative_status": "informative default choice",
        "description": "Informative default choice for spatial temperature averaging in residential buildings.",
        "formula_application_default": True,
        "option_a_same_heating_setpoint_default": "not_applicable",
        "option_c_uncoupled_zones_default": "not_applicable",
        "option_d_coupled_zones_default": "not_applicable",
        "fmod_t": 0.8,
        "fmod_sp": 0.5,
        "h_int_spec_w_m2k": 2.0,
        "unit_note": "The clause text defines H_H_int_spec as W/(m2*K); Table B.6 typography is normalized here to W/(m2*K).",
    },
}


def get_spatial_temperature_averaging_choice_tables() -> dict[str, dict[str, object]]:
    """
    Summary:
        Return Annex A.6 and Annex B.6 spatial temperature averaging choice/default metadata.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.6
        Annex: A and B
        Equation/Table: Table A.6 and Table B.6
        Audit ID: ISO52016_TBL_A_6 / ISO52016_TBL_B_6
        Normative status: normative template and informative default choice

    Mathematical form:
        Data lookup only; no equation is evaluated.

    Parameters:
        None:
            Type: none
            Unit: none
            Meaning: This function has no input parameters.
            Valid range: not applicable
            Source: not applicable

    Returns:
        Type: dict[str, dict[str, object]]
        Unit: mixed metadata units
        Meaning: Normalized Annex A.6/B.6 choice/default metadata for residential spatial temperature averaging.

    Assumptions:
        - Table B.6 values are exposed as informative defaults only.
        - Defaults are not applied silently by calculation functions.

    Sign convention:
        - Not applicable; this function returns metadata and dimensionless/default coefficient values.

    Unit convention:
        - fmod_t and fmod_sp are dimensionless.
        - h_int_spec_w_m2k is W/(m2*K), following the Clause 6.4.6 variable definition.

    Applicability:
        - Valid for callers that need to explicitly choose Clause 6.4.6 Option B/default parameters.

    Limitations:
        - This function does not select the applicable national or regional data sheet.
        - This function does not perform the spatial-average temperature calculation.

    Raises:
        None: This function does not raise under normal operation.

    Examples:
        >>> get_spatial_temperature_averaging_choice_tables()["ISO52016_TBL_B_6"]["fmod_t"]
        0.8

    Tests:
        Unit tests:
            - tests/test_tables.py::test_spatial_temperature_averaging_choice_tables
        Validation cases:
            - none_in_v0_5

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return {key: dict(value) for key, value in _SPATIAL_TEMPERATURE_AVERAGING_CHOICE_TABLES.items()}


def get_table_b6_spatial_temperature_averaging_defaults() -> dict[str, float]:
    """
    Summary:
        Return the numeric informative default factors from Annex B.6 for spatial temperature averaging.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.6
        Annex: B
        Equation/Table: Table B.6
        Audit ID: ISO52016_TBL_B_6
        Normative status: informative default choice

    Mathematical form:
        Data lookup only; returns fmod_t, fmod_sp, and H_H_int_spec.

    Parameters:
        None:
            Type: none
            Unit: none
            Meaning: This function has no input parameters.
            Valid range: not applicable
            Source: not applicable

    Returns:
        Type: dict[str, float]
        Unit: mixed; fmod values dimensionless and h_int_spec in W/(m2*K)
        Meaning: Numeric Table B.6 defaults for explicit use by callers.

    Assumptions:
        - Table B.6 is informative and may be overridden by a national or regional data sheet.
        - Returning defaults does not mean they were automatically selected for a calculation.

    Sign convention:
        - Returned factors and coefficient are non-negative.

    Unit convention:
        - fmod_t and fmod_sp are dimensionless.
        - h_int_spec_w_m2k is W/(m2*K).

    Applicability:
        - Valid for Clause 6.4.6 Option B example/precheck calculations when the caller explicitly chooses Annex B defaults.

    Limitations:
        - This function does not apply the defaults to any model.
        - This function does not check national annex requirements.

    Raises:
        None: This function does not raise under normal operation.

    Examples:
        >>> get_table_b6_spatial_temperature_averaging_defaults()["fmod_sp"]
        0.5

    Tests:
        Unit tests:
            - tests/test_tables.py::test_table_b6_spatial_temperature_averaging_defaults
        Validation cases:
            - none_in_v0_5

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    data = _SPATIAL_TEMPERATURE_AVERAGING_CHOICE_TABLES["ISO52016_TBL_B_6"]
    return {
        "fmod_t": float(data["fmod_t"]),
        "fmod_sp": float(data["fmod_sp"]),
        "h_int_spec_w_m2k": float(data["h_int_spec_w_m2k"]),
    }


_THERMAL_COUPLING_CHOICE_TABLES: dict[str, dict[str, object]] = {
    "ISO52016_TBL_A_7": {
        "audit_id": "ISO52016_TBL_A_7",
        "table_number": "A.7",
        "clause": "Annex A / 6.4.7",
        "normative_status": "normative template",
        "description": "Template for choosing between calculations with thermally coupled or uncoupled thermal zones.",
        "allowed_choices": ["thermally_uncoupled", "thermally_coupled", "both_methods_allowed"],
        "only_one_yes_per_application": True,
        "application_columns": "data_sheet_required",
    },
    "ISO52016_TBL_A_8": {
        "audit_id": "ISO52016_TBL_A_8",
        "table_number": "A.8",
        "clause": "Annex A / 6.4.7",
        "normative_status": "normative template",
        "description": "Template for thermal coupling properties in case of thermally coupled zones.",
        "quantities": {
            "transmission_heat_transfer_between_zones": {"symbol": "Htr,zy", "unit": "W/K", "valid_range": ">= 0"},
            "ventilation_heat_transfer_from_zone_z_to_zone_y": {"symbol": "Hve,z->y", "unit": "W/K", "valid_range": ">= 0"},
            "ventilation_heat_transfer_from_zone_y_to_zone_z": {"symbol": "Hve,y->z", "unit": "W/K", "valid_range": ">= 0"},
        },
    },
    "ISO52016_TBL_B_7": {
        "audit_id": "ISO52016_TBL_B_7",
        "table_number": "B.7",
        "clause": "Annex B / 6.4.7",
        "normative_status": "informative default choice",
        "description": "Informative default choice between thermally uncoupled and thermally coupled calculations.",
        "default_selection": "thermally_uncoupled",
        "thermally_uncoupled_default": True,
        "thermally_coupled_default": False,
        "both_methods_allowed_default": False,
    },
    "ISO52016_TBL_B_8": {
        "audit_id": "ISO52016_TBL_B_8",
        "table_number": "B.8",
        "clause": "Annex B / 6.4.7",
        "normative_status": "informative default values",
        "description": "Informative default thermal coupling properties in case thermally coupled zones are selected.",
        "default_values_available": False,
        "transmission_heat_transfer_between_zones": "not_applicable",
        "ventilation_heat_transfer_from_zone_z_to_zone_y": "not_applicable",
        "ventilation_heat_transfer_from_zone_y_to_zone_z": "not_applicable",
    },
}


def get_thermal_coupling_choice_tables() -> dict[str, dict[str, object]]:
    """
    Summary:
        Return Annex A.7/A.8 and Annex B.7/B.8 thermal-coupling choice/default metadata.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.7
        Annex: A and B
        Equation/Table: Table A.7, Table A.8, Table B.7, and Table B.8
        Audit ID: ISO52016_TBL_A_7 / ISO52016_TBL_A_8 / ISO52016_TBL_B_7 / ISO52016_TBL_B_8
        Normative status: normative template and informative default choice/value metadata

    Mathematical form:
        Data lookup only; no equation is evaluated.

    Parameters:
        None:
            Type: none
            Unit: none
            Meaning: This function has no input parameters.
            Valid range: not applicable
            Source: not applicable

    Returns:
        Type: dict[str, dict[str, object]]
        Unit: mixed metadata units
        Meaning: Normalized Annex A.7/A.8/B.7/B.8 metadata for thermal-coupling method choice and coupling properties.

    Assumptions:
        - Table B.7/B.8 values are informative defaults only.
        - Defaults are not applied silently by calculation functions.

    Sign convention:
        - Heat-transfer quantities referenced by Table A.8 are non-negative.

    Unit convention:
        - Coupling heat-transfer coefficients are W/K.
        - Method choices are dimensionless identifiers.

    Applicability:
        - Valid for callers that need to document or explicitly select Clause 6.4.7 thermal-coupling choices.

    Limitations:
        - This function does not implement Annex D coupled-zone calculation rules.
        - This function does not select national or regional data-sheet choices.

    Raises:
        None: This function does not raise under normal operation.

    Examples:
        >>> get_thermal_coupling_choice_tables()["ISO52016_TBL_B_7"]["default_selection"]
        'thermally_uncoupled'

    Tests:
        Unit tests:
            - tests/test_tables.py::test_thermal_coupling_choice_tables
        Validation cases:
            - none_in_v0_6

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return {key: dict(value) for key, value in _THERMAL_COUPLING_CHOICE_TABLES.items()}


def get_table_b7_default_thermal_coupling_selection() -> str:
    """
    Summary:
        Return the informative Table B.7 default thermal-coupling method selection.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.7
        Annex: B
        Equation/Table: Table B.7
        Audit ID: ISO52016_TBL_B_7
        Normative status: informative default choice

    Mathematical form:
        default_selection = thermally_uncoupled.

    Parameters:
        None:
            Type: none
            Unit: none
            Meaning: This function has no input parameters.
            Valid range: not applicable
            Source: not applicable

    Returns:
        Type: str
        Unit: dimensionless identifier
        Meaning: Informative default method selection from Table B.7.

    Assumptions:
        - The caller has explicitly decided to use the informative Annex B default.
        - The returned value is not a national or legal choice.

    Sign convention:
        - Not applicable; this function returns a method-choice identifier.

    Unit convention:
        - The returned value is dimensionless text.

    Applicability:
        - Valid only as an explicit selection when Annex B informative defaults are accepted.

    Limitations:
        - This function does not apply the default automatically in any calculation.
        - It does not replace a national or regional data sheet.

    Raises:
        None: This function does not raise under normal operation.

    Examples:
        >>> get_table_b7_default_thermal_coupling_selection()
        'thermally_uncoupled'

    Tests:
        Unit tests:
            - tests/test_tables.py::test_table_b7_default_thermal_coupling_selection
        Validation cases:
            - none_in_v0_6

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return str(_THERMAL_COUPLING_CHOICE_TABLES["ISO52016_TBL_B_7"]["default_selection"])


def get_table_b8_default_thermal_coupling_properties() -> dict[str, object]:
    """
    Summary:
        Return the informative Table B.8 default thermal-coupling property metadata.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.7
        Annex: B
        Equation/Table: Table B.8
        Audit ID: ISO52016_TBL_B_8
        Normative status: informative default values

    Mathematical form:
        Data lookup only; Table B.8 contains not-applicable default entries in v0.7 metadata.

    Parameters:
        None:
            Type: none
            Unit: none
            Meaning: This function has no input parameters.
            Valid range: not applicable
            Source: not applicable

    Returns:
        Type: dict[str, object]
        Unit: mixed metadata
        Meaning: Metadata stating that no numeric coupling-property defaults are available from Table B.8.

    Assumptions:
        - A thermally coupled calculation requires explicit coupling-property input or a national/regional data sheet.
        - No numeric defaults are invented by this package.

    Sign convention:
        - Not applicable; this function returns metadata rather than numerical coefficients.

    Unit convention:
        - Coupling coefficients, when supplied externally, are W/K.
        - Returned not-applicable entries have no physical unit.

    Applicability:
        - Valid for documenting why v0.7 requires explicit coupling inputs for a coupled-zone precheck.

    Limitations:
        - This function does not supply numeric Htr or Hve defaults.
        - It does not implement Annex D coupled-zone calculation rules.

    Raises:
        None: This function does not raise under normal operation.

    Examples:
        >>> get_table_b8_default_thermal_coupling_properties()["default_values_available"]
        False

    Tests:
        Unit tests:
            - tests/test_tables.py::test_table_b8_default_thermal_coupling_properties
        Validation cases:
            - none_in_v0_6

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return dict(_THERMAL_COUPLING_CHOICE_TABLES["ISO52016_TBL_B_8"])
