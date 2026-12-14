"""Audited table lookup helpers for ISO 52016-3 control data."""

from __future__ import annotations

from pathlib import Path
import csv


def load_control_table_records(data_filename: str, project_root: str | Path | None = None) -> list[dict[str, str]]:
    """
    Summary:
        Load an implemented ISO 52016-3 control table from the package data directory.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.6, 6.8.2, 6.8.3 and 6.8.7.1
        Annex: none
        Equation/Table: Tables 21, 22, 23 and 33
        Audit ID: ISO52016-3-TABLE-LOOKUP-LOAD
        Normative status: normative

    Mathematical form:
        Read a named CSV table and return each row as a string-valued mapping without changing standard identifiers.

    Parameters:
        data_filename:
            Type: str
            Unit: filename
            Meaning: CSV filename in the package data directory.
            Valid range: Existing CSV file name such as control_types.csv.
            Source: package data registry
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Root folder containing the data directory.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: list[dict[str, str]]
        Unit: dimensionless
        Meaning: Table records as dictionaries keyed by CSV column names.

    Assumptions:
        - Implemented table data are stored as UTF-8 CSV files.
        - CSV values are not converted unless a dedicated lookup function documents conversion.

    Sign convention:
        - Not applicable; table identifiers and parameter values are read without signed physical calculations.

    Unit convention:
        - Units are represented by the unit column in the CSV record.
        - No implicit unit conversion is performed.

    Applicability:
        - Applicable to audited table data for control types, conditions/events, sensors and reference control parameters.

    Limitations:
        - This helper does not validate whether a table is complete with respect to the original standard; unit tests check known row counts and values.

    Raises:
        FileNotFoundError: If the requested CSV table is missing.
        ValueError: If the filename is empty or does not end with .csv.

    Examples:
        >>> len(load_control_table_records('control_types.csv'))
        5

    Tests:
        Unit tests:
            - tests/test_tables.py::test_control_type_table_lookup
            - tests/test_tables.py::test_reference_control_parameter_values
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not data_filename or not data_filename.endswith(".csv"):
        raise ValueError("data_filename must be a non-empty CSV filename")
    root = Path(project_root) if project_root is not None else Path(__file__).resolve().parents[1]
    path = root / "data" / data_filename
    with path.open(newline="", encoding="utf-8") as handle:
        return list(csv.DictReader(handle))


def list_control_types(project_root: str | Path | None = None) -> list[dict[str, str]]:
    """
    Summary:
        Return the ISO 52016-3 Table 21 control-type registry.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.6
        Annex: none
        Equation/Table: Table 21
        Audit ID: ISO52016-3-TBL-021
        Normative status: normative

    Mathematical form:
        Table lookup for control-level identifiers CNTRL_PAS, CNTRL_MAN, CNTRL_MOT, CNTRL_AUTO and CNTRL_INTEGR.

    Parameters:
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Root folder containing data/control_types.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: list[dict[str, str]]
        Unit: dimensionless
        Meaning: Control type rows with level, name, identifier and description.

    Assumptions:
        - The printed identifier for motorized control is normalized to CNTRL_MOT without internal spacing.
        - Level 4 integrated control is listed, but ISO 52016-3 does not specify a reference control scenario for it.

    Sign convention:
        - Not applicable; control levels are categorical identifiers.

    Unit convention:
        - Control levels are dimensionless integers stored as strings in the CSV file.

    Applicability:
        - Applicable when selecting the control type for an adaptive building envelope element.

    Limitations:
        - Does not select a scenario; it only returns the controlled vocabulary.

    Raises:
        FileNotFoundError: If data/control_types.csv is missing.

    Examples:
        >>> get_control_type('CNTRL_AUTO')['level']
        '3'

    Tests:
        Unit tests:
            - tests/test_tables.py::test_control_type_table_lookup
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return load_control_table_records("control_types.csv", project_root)


def get_control_type(identifier: str, project_root: str | Path | None = None) -> dict[str, str]:
    """
    Summary:
        Return one ISO 52016-3 Table 21 control type by identifier.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.6
        Annex: none
        Equation/Table: Table 21
        Audit ID: ISO52016-3-TBL-021-LOOKUP
        Normative status: normative

    Mathematical form:
        Select the unique row where row.identifier equals the requested identifier.

    Parameters:
        identifier:
            Type: str
            Unit: dimensionless
            Meaning: Control type identifier.
            Valid range: CNTRL_PAS, CNTRL_MAN, CNTRL_MOT, CNTRL_AUTO or CNTRL_INTEGR.
            Source: Table 21 / user input schema
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Root folder containing data/control_types.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: dict[str, str]
        Unit: dimensionless
        Meaning: Matching control type row.

    Assumptions:
        - Identifiers are compared exactly after stripping leading and trailing whitespace.
        - No national control-type extension is silently added.

    Sign convention:
        - Not applicable; the function returns categorical data.

    Unit convention:
        - Level is dimensionless and remains encoded as a string.

    Applicability:
        - Applicable before choosing active or passive control-scenario logic.

    Limitations:
        - Does not validate whether the chosen control type is compatible with a specific product.

    Raises:
        KeyError: If identifier is not present in Table 21 lookup data.

    Examples:
        >>> get_control_type('CNTRL_PAS')['level']
        '0'

    Tests:
        Unit tests:
            - tests/test_tables.py::test_control_type_table_lookup
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    target = identifier.strip()
    for row in list_control_types(project_root):
        if row["identifier"] == target:
            return row
    raise KeyError(f"Unknown ISO 52016-3 control type identifier: {identifier!r}")


def list_control_condition_events(project_root: str | Path | None = None) -> list[dict[str, str]]:
    """
    Summary:
        Return the ISO 52016-3 Table 22 condition and event mode registry.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.2
        Annex: none
        Equation/Table: Table 22
        Audit ID: ISO52016-3-TBL-022
        Normative status: normative

    Mathematical form:
        Table lookup for control-mode identifiers and their possible categorical values.

    Parameters:
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Root folder containing data/control_conditions_events.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: list[dict[str, str]]
        Unit: dimensionless
        Meaning: Condition/event rows with mode identifier and possible values.

    Assumptions:
        - Table 22 values are controlled vocabulary, not calculated states.
        - Peak shaving and view-in protection are retained as imposed-condition rows.

    Sign convention:
        - Not applicable; mode values are categorical.

    Unit convention:
        - Mode values are dimensionless identifiers.

    Applicability:
        - Applicable to active control scenario construction and input-schema validation.

    Limitations:
        - Does not implement the methods from Tables 24 to 31.

    Raises:
        FileNotFoundError: If data/control_conditions_events.csv is missing.

    Examples:
        >>> get_control_condition_event('DAY-MODE')['value_1']
        'DA'

    Tests:
        Unit tests:
            - tests/test_tables.py::test_control_conditions_events_table_lookup
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return load_control_table_records("control_conditions_events.csv", project_root)


def get_control_condition_event(mode_identifier: str, project_root: str | Path | None = None) -> dict[str, str]:
    """
    Summary:
        Return one ISO 52016-3 Table 22 condition/event row by mode identifier.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.2
        Annex: none
        Equation/Table: Table 22
        Audit ID: ISO52016-3-TBL-022-LOOKUP
        Normative status: normative

    Mathematical form:
        Select the unique row where row.mode_identifier equals the requested mode identifier.

    Parameters:
        mode_identifier:
            Type: str
            Unit: dimensionless
            Meaning: Control condition or event mode identifier.
            Valid range: DAY-MODE, HC-MODE, TINT-MODE, RAD-MODE, OCC-MODE, GLARE-MODE, DAYL-MODE, HFLOW-MODE, PEAK-MODE or NOVIEWIN-MODE.
            Source: Table 22 / scenario input
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Root folder containing data/control_conditions_events.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: dict[str, str]
        Unit: dimensionless
        Meaning: Matching condition/event mode row.

    Assumptions:
        - Mode identifiers are compared exactly after stripping leading and trailing whitespace.
        - The function does not infer aliases used in later Annex C state strings.

    Sign convention:
        - Not applicable; the function returns categorical data.

    Unit convention:
        - Mode values are dimensionless identifiers.

    Applicability:
        - Applicable when validating a reference-control scenario configuration.

    Limitations:
        - Annex C state-string parsing is deferred to a later package version.

    Raises:
        KeyError: If the mode identifier is not present in Table 22 lookup data.

    Examples:
        >>> get_control_condition_event('RAD-MODE')['value_2']
        'RH'

    Tests:
        Unit tests:
            - tests/test_tables.py::test_control_conditions_events_table_lookup
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    target = mode_identifier.strip()
    for row in list_control_condition_events(project_root):
        if row["mode_identifier"] == target:
            return row
    raise KeyError(f"Unknown ISO 52016-3 condition/event mode identifier: {mode_identifier!r}")


def list_control_sensors(project_root: str | Path | None = None) -> list[dict[str, str]]:
    """
    Summary:
        Return the ISO 52016-3 Table 23 possible-sensor registry.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.3
        Annex: none
        Equation/Table: Table 23
        Audit ID: ISO52016-3-TBL-023
        Normative status: normative

    Mathematical form:
        Table lookup for external and internal variables that can be used to detect control conditions or events.

    Parameters:
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Root folder containing data/control_sensors.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: list[dict[str, str]]
        Unit: dimensionless
        Meaning: Sensor/variable rows with symbol, unit, category and source comment.

    Assumptions:
        - Symbols are preserved as standard notation in data rows.
        - User-facing code variables remain unit-explicit outside this table registry.

    Sign convention:
        - Not applicable; sensor records do not define positive or negative heat-flow signs.

    Unit convention:
        - Physical units are reported in the unit column and are not converted.

    Applicability:
        - Applicable to control-configuration schemas and reporting of selected sensors.

    Limitations:
        - Does not calculate sensor values; many values are supplied by climate input or ISO 52016-1 interfaces.

    Raises:
        FileNotFoundError: If data/control_sensors.csv is missing.

    Examples:
        >>> get_control_sensor('θint;op')['unit']
        '°C'

    Tests:
        Unit tests:
            - tests/test_tables.py::test_control_sensors_table_lookup
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return load_control_table_records("control_sensors.csv", project_root)


def get_control_sensor(symbol: str, project_root: str | Path | None = None) -> dict[str, str]:
    """
    Summary:
        Return one ISO 52016-3 Table 23 sensor or control variable by symbol.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.3
        Annex: none
        Equation/Table: Table 23
        Audit ID: ISO52016-3-TBL-023-LOOKUP
        Normative status: normative

    Mathematical form:
        Select the unique row where row.symbol equals the requested standard symbol.

    Parameters:
        symbol:
            Type: str
            Unit: dimensionless
            Meaning: Standard symbol of the sensor or modelled control variable.
            Valid range: A symbol listed in data/control_sensors.csv, for example Isol;w or θint;op.
            Source: Table 23 / selected control method
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Root folder containing data/control_sensors.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: dict[str, str]
        Unit: dimensionless
        Meaning: Matching sensor/control-variable row.

    Assumptions:
        - Symbols are compared exactly after stripping leading and trailing whitespace.
        - No semantic aliasing is applied.

    Sign convention:
        - Not applicable; sensor records are metadata.

    Unit convention:
        - Returned unit is the unit stated in Table 23 data.

    Applicability:
        - Applicable when validating or reporting a control-sensor selection.

    Limitations:
        - Technology-specific symbols are represented by a placeholder row until a specific product model is added.

    Raises:
        KeyError: If the symbol is not present in Table 23 lookup data.

    Examples:
        >>> get_control_sensor('EV;e;w')['unit']
        'lx'

    Tests:
        Unit tests:
            - tests/test_tables.py::test_control_sensors_table_lookup
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    target = symbol.strip()
    for row in list_control_sensors(project_root):
        if row["symbol"] == target:
            return row
    raise KeyError(f"Unknown ISO 52016-3 control sensor symbol: {symbol!r}")


def list_reference_control_parameters(project_root: str | Path | None = None) -> list[dict[str, str]]:
    """
    Summary:
        Return ISO 52016-3 Table 33 reference-control parameter values.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.7.1
        Annex: none
        Equation/Table: Table 33
        Audit ID: ISO52016-3-TBL-033
        Normative status: normative

    Mathematical form:
        Table lookup for reference-control thresholds and coefficients, retaining deferred or external-reference values as explicit statuses.

    Parameters:
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Root folder containing data/control_parameter_values.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: list[dict[str, str]]
        Unit: dimensionless
        Meaning: Reference-control parameter rows with symbol, value, unit and value status.

    Assumptions:
        - Numeric values are stored as strings to preserve source-table traceability.
        - Coefficients marked as to be determined are not defaulted.

    Sign convention:
        - Temperature thresholds increase in the positive Celsius direction.
        - No heat-flow sign convention is calculated by this lookup.

    Unit convention:
        - Parameter units are provided in the unit column.
        - No implicit conversion between lux, W/m2 or °C is performed.

    Applicability:
        - Applicable to reference control scenario setup before Annex C state tables are evaluated.

    Limitations:
        - Radiation limits are deferred to Annex C because Table 33 states that they vary per situation.

    Raises:
        FileNotFoundError: If data/control_parameter_values.csv is missing.

    Examples:
        >>> get_reference_control_parameter('theta_int_op_lim_tn_c')['value']
        '22'

    Tests:
        Unit tests:
            - tests/test_tables.py::test_reference_control_parameter_values
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return load_control_table_records("control_parameter_values.csv", project_root)


def get_reference_control_parameter(parameter_id: str, project_root: str | Path | None = None) -> dict[str, str]:
    """
    Summary:
        Return one ISO 52016-3 Table 33 reference-control parameter by package parameter identifier.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.7.1
        Annex: none
        Equation/Table: Table 33
        Audit ID: ISO52016-3-TBL-033-LOOKUP
        Normative status: normative

    Mathematical form:
        Select the unique row where row.parameter_id equals the requested parameter identifier.

    Parameters:
        parameter_id:
            Type: str
            Unit: dimensionless
            Meaning: Package-stable identifier for a Table 33 parameter.
            Valid range: A parameter_id listed in data/control_parameter_values.csv.
            Source: Table 33 data extraction
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Root folder containing data/control_parameter_values.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: dict[str, str]
        Unit: dimensionless
        Meaning: Matching parameter row with symbol, value, unit and value_status.

    Assumptions:
        - Parameter identifiers are package-level stable names with explicit unit suffixes where numeric values have units.
        - Non-numeric entries remain explicit through the value_status field.

    Sign convention:
        - Positive threshold values use the source-table unit convention.

    Unit convention:
        - Values are returned as strings with a separate unit field.
        - Callers must convert strings to numeric types explicitly and test that conversion.

    Applicability:
        - Applicable to reference-control setup for HC-MODE, TINT-MODE, GLARE-MODE and DAYL-MODE thresholds.

    Limitations:
        - Does not resolve Annex C radiation thresholds or ISO 52016-1 occupancy patterns.

    Raises:
        KeyError: If parameter_id is not present in Table 33 lookup data.

    Examples:
        >>> get_reference_control_parameter('p_dglare_lim_gy_automated')['value']
        '0.45'

    Tests:
        Unit tests:
            - tests/test_tables.py::test_reference_control_parameter_values
        Validation cases:
            - none_in_v0_3

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    target = parameter_id.strip()
    for row in list_reference_control_parameters(project_root):
        if row["parameter_id"] == target:
            return row
    raise KeyError(f"Unknown ISO 52016-3 reference-control parameter_id: {parameter_id!r}")
