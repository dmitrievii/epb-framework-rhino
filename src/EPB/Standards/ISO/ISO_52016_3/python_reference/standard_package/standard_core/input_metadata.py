"""Audited input-table metadata for ISO 52016-3 Tables 7 to 17."""

from __future__ import annotations

from pathlib import Path
import csv
from typing import Any


def _root(project_root: str | Path | None = None) -> Path:
    return Path(project_root) if project_root is not None else Path(__file__).resolve().parents[1]


def load_input_table_records(data_filename: str, project_root: str | Path | None = None) -> list[dict[str, str]]:
    """
    Summary:
        Load one audited ISO 52016-3 input-table metadata CSV file.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.3.2 to 6.3.5
        Annex: none
        Equation/Table: Tables 7 to 17
        Audit ID: ISO52016-3-TBL-007-017-LOAD
        Normative status: normative

    Mathematical form:
        Read a named CSV table and return its rows as string-valued dictionaries.

    Parameters:
        data_filename:
            Type: str
            Unit: filename
            Meaning: CSV filename in the package data directory.
            Valid range: Existing CSV filename ending in .csv.
            Source: package data registry
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Package root containing the data directory.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: list[dict[str, str]]
        Unit: dimensionless
        Meaning: CSV records keyed by column names.

    Assumptions:
        - Metadata values are stored as UTF-8 CSV.
        - Numeric range fields remain textual until a dedicated validator interprets them.

    Sign convention:
        - Not applicable; this loader does not calculate signed heat flow or energy quantities.

    Unit convention:
        - Units are preserved from the metadata unit column.
        - No implicit unit conversion is performed.

    Applicability:
        - Applicable to the implemented metadata support for Tables 7 to 17.

    Limitations:
        - This loader does not prove that externally referenced ISO 15099 or ISO 52022-3 inputs are sufficient for a detailed solver.

    Raises:
        ValueError: If the filename is empty or is not a CSV filename.
        FileNotFoundError: If the requested data file is missing.

    Examples:
        >>> len(load_input_table_records('input_data_metadata_7_to_17.csv')) > 0
        True

    Tests:
        Unit tests:
            - tests/test_input_tables_7_to_17.py::test_input_metadata_loader_and_row_count
        Validation cases:
            - none_in_v0_10

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not data_filename or not data_filename.endswith(".csv"):
        raise ValueError("data_filename must be a non-empty CSV filename")
    path = _root(project_root) / "data" / data_filename
    with path.open(newline="", encoding="utf-8") as handle:
        return list(csv.DictReader(handle))


def list_input_data_metadata(table_number: str | None = None, project_root: str | Path | None = None) -> list[dict[str, str]]:
    """
    Summary:
        Return implemented metadata rows for ISO 52016-3 input data Tables 7, 8, 9, 16 and 17.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.3.2, 6.3.3, 6.3.4 and 6.3.5
        Annex: none
        Equation/Table: Tables 7, 8, 9, 16 and 17
        Audit ID: ISO52016-3-TBL-007-009-016-017-LIST
        Normative status: normative

    Mathematical form:
        Select all input metadata rows or only rows matching the requested table number.

    Parameters:
        table_number:
            Type: str | None
            Unit: dimensionless
            Meaning: Optional source table number such as Table 7 or Table 17.
            Valid range: Table 7, Table 8, Table 9, Table 16, Table 17 or None.
            Source: caller
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Package root containing data/input_data_metadata_7_to_17.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: list[dict[str, str]]
        Unit: dimensionless
        Meaning: Matching metadata rows.

    Assumptions:
        - Table 10 to Table 15 are represented by selection-template and vocabulary helper functions rather than physical input metadata rows.
        - Empty table_number means all implemented physical/control/climate input metadata rows are returned.

    Sign convention:
        - Not applicable; metadata listing does not calculate directional quantities.

    Unit convention:
        - Units remain the textual units declared in the metadata rows.

    Applicability:
        - Applicable for schema generation, UI field definition and audit traceability of user-facing inputs.

    Limitations:
        - Does not provide a complete detailed adaptive-envelope solver input contract.

    Raises:
        KeyError: If table_number is provided and no row exists for it.

    Examples:
        >>> len(list_input_data_metadata('Table 7'))
        3

    Tests:
        Unit tests:
            - tests/test_input_tables_7_to_17.py::test_input_metadata_table7_lookup
        Validation cases:
            - none_in_v0_10

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    rows = load_input_table_records("input_data_metadata_7_to_17.csv", project_root)
    if table_number is None:
        return rows
    matches = [row for row in rows if row["table_number"] == table_number]
    if not matches:
        raise KeyError(f"No input metadata rows found for {table_number!r}")
    return matches


def get_input_data_metadata(variable_id: str, project_root: str | Path | None = None) -> dict[str, str]:
    """
    Summary:
        Return one ISO 52016-3 Tables 7 to 17 input metadata row by package variable identifier.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.3.2 to 6.3.5
        Annex: none
        Equation/Table: Tables 7 to 17
        Audit ID: ISO52016-3-TBL-007-017-METADATA-LOOKUP
        Normative status: normative

    Mathematical form:
        Select the unique metadata row where row.variable_id equals the requested identifier.

    Parameters:
        variable_id:
            Type: str
            Unit: dimensionless
            Meaning: Unit-explicit package variable identifier.
            Valid range: Identifier present in data/input_data_metadata_7_to_17.csv.
            Source: schema/UI/caller
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Package root containing the input metadata CSV file.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: dict[str, str]
        Unit: dimensionless
        Meaning: Metadata row for the requested input field.

    Assumptions:
        - Variable identifiers are package identifiers, not necessarily the original standard symbols.
        - Original symbols are retained in the symbol column.

    Sign convention:
        - Positive signs follow the meaning in the metadata row; this lookup itself has no sign convention.

    Unit convention:
        - The unit column is authoritative for the field; no conversion is applied.

    Applicability:
        - Applicable when building case schemas, UI forms or audit reports for selected ISO 52016-3 inputs.

    Limitations:
        - Does not calculate missing values from other EPB modules.

    Raises:
        KeyError: If variable_id is not present in the metadata table.

    Examples:
        >>> get_input_data_metadata('u_value_state_w_m2k')['unit']
        'W/(m2.K)'

    Tests:
        Unit tests:
            - tests/test_input_tables_7_to_17.py::test_input_metadata_table7_lookup
        Validation cases:
            - none_in_v0_10

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    key = variable_id.strip()
    for row in list_input_data_metadata(project_root=project_root):
        if row["variable_id"] == key:
            return row
    raise KeyError(f"Unknown ISO 52016-3 input metadata variable_id: {variable_id}")


def validate_input_value_against_metadata(variable_id: str, value: Any, project_root: str | Path | None = None) -> dict[str, Any]:
    """
    Summary:
        Check a numeric input value against the practical validity interval recorded for a metadata row.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.3.2 to 6.3.5
        Annex: none
        Equation/Table: Tables 7, 8, 9, 16 and 17
        Audit ID: ISO52016-3-TBL-007-017-RANGE-CHECK
        Normative status: normative

    Mathematical form:
        If finite min/max bounds are available, evaluate lower_bound <= value <= upper_bound.

    Parameters:
        variable_id:
            Type: str
            Unit: dimensionless
            Meaning: Package variable identifier to validate.
            Valid range: Identifier present in data/input_data_metadata_7_to_17.csv.
            Source: schema/UI/caller
        value:
            Type: Any
            Unit: row-specific
            Meaning: Candidate numeric input value.
            Valid range: Row-specific practical validity interval where defined.
            Source: user input
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Package root containing the input metadata CSV file.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: Validation record with pass/fail flag, unit, bounds and comment.

    Assumptions:
        - Empty lower or upper bounds mean the bound is not specified in the implemented metadata.
        - Non-numeric placeholder rows are reported as not range-checkable rather than invented.

    Sign convention:
        - Bounds retain the sign convention of the referenced input quantity.

    Unit convention:
        - The provided value must already be in the unit declared by the metadata row.
        - No implicit unit conversion is performed.

    Applicability:
        - Applicable for lightweight pre-validation of user-facing inputs.

    Limitations:
        - Practical validity intervals from the standard are informative unless explicitly normative in the referenced table context.

    Raises:
        KeyError: If variable_id is unknown.
        TypeError: If a range-checkable value is not numeric.

    Examples:
        >>> validate_input_value_against_metadata('g_value_state_dimensionless', 0.45)['passed']
        True

    Tests:
        Unit tests:
            - tests/test_input_tables_7_to_17.py::test_input_metadata_range_validation
        Validation cases:
            - none_in_v0_10

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    row = get_input_data_metadata(variable_id, project_root)
    lower = row.get("validity_min", "")
    upper = row.get("validity_max", "")
    result: dict[str, Any] = {
        "variable_id": row["variable_id"],
        "unit": row["unit"],
        "lower_bound": lower or None,
        "upper_bound": upper or None,
        "range_checkable": bool(lower or upper),
        "passed": None,
        "comment": "",
    }
    if not (lower or upper):
        result["comment"] = "No finite numeric validity interval is implemented for this metadata row."
        return result
    if not isinstance(value, (int, float)):
        raise TypeError("value must be numeric for range-checkable metadata rows")
    numeric = float(value)
    passed = True
    if lower:
        passed = passed and numeric >= float(lower)
    if upper:
        passed = passed and numeric <= float(upper)
    result["passed"] = passed
    result["value"] = numeric
    result["comment"] = "Value is inside the implemented validity interval." if passed else "Value is outside the implemented validity interval."
    return result


def list_ventilation_modes(project_root: str | Path | None = None) -> list[dict[str, str]]:
    """
    Summary:
        Return the ventilation-mode vocabulary used by ISO 52016-3 Tables 10 and 19.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.3.3 and 6.4.3.3.1
        Annex: none
        Equation/Table: Tables 10 and 19
        Audit ID: ISO52016-3-TBL-010-019-LIST
        Normative status: normative

    Mathematical form:
        Return all audited rows from data/ventilation_modes.csv.

    Parameters:
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Package root containing data/ventilation_modes.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: list[dict[str, str]]
        Unit: dimensionless
        Meaning: Ventilation mode rows with identifiers and qualitative effects.

    Assumptions:
        - Table 10 is a template and the selectable identifiers are taken from the ventilation modes specified in Clause 6.4.3.3.1.
        - Alternative candidate modes are not silently selected.

    Sign convention:
        - Air-flow direction is represented categorically by identifiers such as AVF_EI and AVF_IE.

    Unit convention:
        - No physical units are assigned to categorical ventilation mode identifiers.

    Applicability:
        - Applicable to actively ventilated cavity input configuration and Table 34 rule selection.

    Limitations:
        - Does not calculate air-flow rates or pressure differences.

    Raises:
        FileNotFoundError: If data/ventilation_modes.csv is missing.

    Examples:
        >>> len(list_ventilation_modes())
        5

    Tests:
        Unit tests:
            - tests/test_input_tables_7_to_17.py::test_ventilation_modes_and_types
        Validation cases:
            - none_in_v0_10

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return load_input_table_records("ventilation_modes.csv", project_root)


def get_ventilation_mode(identifier: str, project_root: str | Path | None = None) -> dict[str, str]:
    """
    Summary:
        Return one Table 10/19 ventilation mode by AVF identifier.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.3.3 and 6.4.3.3.1
        Annex: none
        Equation/Table: Tables 10 and 19
        Audit ID: ISO52016-3-TBL-010-019-LOOKUP
        Normative status: normative

    Mathematical form:
        Select the unique row where row.identifier equals the requested AVF mode identifier.

    Parameters:
        identifier:
            Type: str
            Unit: dimensionless
            Meaning: Ventilation mode identifier.
            Valid range: AVF_BUF, AVF_IE, AVF_EI, AVF_II or AVF_EE.
            Source: Table 19 / user input schema
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Package root containing data/ventilation_modes.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: dict[str, str]
        Unit: dimensionless
        Meaning: Matching ventilation mode row.

    Assumptions:
        - Identifiers are compared exactly after stripping leading and trailing whitespace.
        - No technology-specific extra mode is silently added.

    Sign convention:
        - Directionality is encoded by the identifier and air_flow_direction field.

    Unit convention:
        - The function returns categorical metadata only.

    Applicability:
        - Applicable when validating AVF mode input for an actively ventilated cavity.

    Limitations:
        - Does not decide whether a mode is feasible for a specific product.

    Raises:
        KeyError: If identifier is not present.

    Examples:
        >>> get_ventilation_mode('AVF_EI')['air_flow_direction']
        'external_to_internal'

    Tests:
        Unit tests:
            - tests/test_input_tables_7_to_17.py::test_ventilation_modes_and_types
        Validation cases:
            - none_in_v0_10

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    key = identifier.strip()
    for row in list_ventilation_modes(project_root):
        if row["identifier"] == key:
            return row
    raise KeyError(f"Unknown ventilation mode identifier: {identifier}")


def list_ventilation_types(project_root: str | Path | None = None) -> list[dict[str, str]]:
    """
    Summary:
        Return the ventilation-type vocabulary used by ISO 52016-3 Tables 11 and 20.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.3.3 and 6.4.3.3.1
        Annex: none
        Equation/Table: Tables 11 and 20
        Audit ID: ISO52016-3-TBL-011-020-LIST
        Normative status: normative

    Mathematical form:
        Return all audited rows from data/ventilation_types.csv.

    Parameters:
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Package root containing data/ventilation_types.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: list[dict[str, str]]
        Unit: dimensionless
        Meaning: Ventilation type rows with identifiers and descriptions.

    Assumptions:
        - Table 11 is a template and the selectable identifiers are taken from Clause 6.4.3.3.1 Table 20.
        - Hybrid ventilation combines natural and mechanical properties but is not expanded into a solver here.

    Sign convention:
        - Not applicable; ventilation types are categorical identifiers.

    Unit convention:
        - No physical unit conversion is performed.

    Applicability:
        - Applicable for actively ventilated cavity input selection.

    Limitations:
        - Does not calculate natural or mechanical air-flow rates.

    Raises:
        FileNotFoundError: If data/ventilation_types.csv is missing.

    Examples:
        >>> len(list_ventilation_types())
        3

    Tests:
        Unit tests:
            - tests/test_input_tables_7_to_17.py::test_ventilation_modes_and_types
        Validation cases:
            - none_in_v0_10

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return load_input_table_records("ventilation_types.csv", project_root)


def get_ventilation_type(identifier: str, project_root: str | Path | None = None) -> dict[str, str]:
    """
    Summary:
        Return one Table 11/20 ventilation type by AVF identifier.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.3.3 and 6.4.3.3.1
        Annex: none
        Equation/Table: Tables 11 and 20
        Audit ID: ISO52016-3-TBL-011-020-LOOKUP
        Normative status: normative

    Mathematical form:
        Select the unique row where row.identifier equals the requested ventilation type identifier.

    Parameters:
        identifier:
            Type: str
            Unit: dimensionless
            Meaning: Ventilation type identifier.
            Valid range: AVF_NAT, AVF_HYB or AVF_MECH.
            Source: Table 20 / user input schema
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Package root containing data/ventilation_types.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: dict[str, str]
        Unit: dimensionless
        Meaning: Matching ventilation type row.

    Assumptions:
        - Identifiers are compared exactly after stripping leading and trailing whitespace.
        - Type selection does not imply a completed airflow-rate model.

    Sign convention:
        - Not applicable; this function returns categorical metadata.

    Unit convention:
        - No physical unit conversion is performed.

    Applicability:
        - Applicable when validating actively ventilated cavity configuration input.

    Limitations:
        - Does not decide if a ventilation type is technically feasible for a product.

    Raises:
        KeyError: If identifier is not present.

    Examples:
        >>> get_ventilation_type('AVF_MECH')['name']
        'Mechanical ventilation'

    Tests:
        Unit tests:
            - tests/test_input_tables_7_to_17.py::test_ventilation_modes_and_types
        Validation cases:
            - none_in_v0_10

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    key = identifier.strip()
    for row in list_ventilation_types(project_root):
        if row["identifier"] == key:
            return row
    raise KeyError(f"Unknown ventilation type identifier: {identifier}")


def list_method_selection_template(project_root: str | Path | None = None) -> list[dict[str, str]]:
    """
    Summary:
        Return the Table 15 method-selection template rows for identifying control conditions and events.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.3.4 and 6.8.4
        Annex: none
        Equation/Table: Table 15
        Audit ID: ISO52016-3-TBL-015-LIST
        Normative status: normative

    Mathematical form:
        Return all audited rows from data/method_selection.csv.

    Parameters:
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Package root containing data/method_selection.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: list[dict[str, str]]
        Unit: dimensionless
        Meaning: Rows defining the scenario-selection fields for DAY-MODE through HFLW-MODE.

    Assumptions:
        - The table is a configuration template; concrete MC/MM/AC/AM method options are implemented or classified separately.
        - A blank implementation status would be ambiguous, so each row carries a metadata_status value.

    Sign convention:
        - Not applicable; method identifiers are categorical.

    Unit convention:
        - No physical unit conversion is performed.

    Applicability:
        - Applicable to scenario configuration, UI generation and audit documentation.

    Limitations:
        - Does not implement every method from Tables 24 to 31.

    Raises:
        FileNotFoundError: If data/method_selection.csv is missing.

    Examples:
        >>> any(row['mode'] == 'RAD-MODE' for row in list_method_selection_template())
        True

    Tests:
        Unit tests:
            - tests/test_input_tables_7_to_17.py::test_method_selection_template_rows
        Validation cases:
            - none_in_v0_10

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return load_input_table_records("method_selection.csv", project_root)
