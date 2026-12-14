"""Reference-table accessors for the ISO 52017-1 audit package."""

from __future__ import annotations

import json
from dataclasses import dataclass
from pathlib import Path
from typing import Any

ALLOWED_IMPLEMENTATION_STATUSES = [
    "implemented",
    "implemented_as_data",
    "implemented_as_validation_reference",
    "no_code_informative",
    "no_code_explanatory",
    "external_reference_required",
    "not_yet_implemented",
]

STANDARD_METADATA = {
    "standard": "ISO 52017-1",
    "version": "2017 / ÖNORM EN ISO 52017-1:2018-02",
    "main_topic": "Generic transient hourly or subhourly calculation procedures for internal temperatures, sensible heat loads, latent heat loads, and moisture balance in a single building thermal zone.",
    "source_file": "OENORM_EN_ISO_52017-1_2018_02_01_en.pdf",
    "package_version": "v1.0_final_audit_validated",
}

REFERENCE_DATA_FILE = "iso52017_reference_tables.json"


@dataclass(frozen=True)
class ReferenceTableRecord:
    """
    Summary:
        Metadata record for one extracted ISO 52017-1 table or table-like reference block.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: Introduction, Clause 4, Clause 6, Annex A or Annex B
        Table/Equation: Table inventory rows TB-52017-001 to TB-52017-007
        Audit ID: table-specific audit_id field

    Fields:
        audit_id:
            Type: str
            Unit: dimensionless
            Meaning: Audit identifier of the table row.
            Required: yes
            Default: none
            Valid range: Non-empty string from table_inventory.csv.
        table_number:
            Type: str
            Unit: dimensionless
            Meaning: Standard table number or unnumbered table descriptor.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        clause:
            Type: str
            Unit: dimensionless
            Meaning: Clause or annex location.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        title:
            Type: str
            Unit: dimensionless
            Meaning: Short non-copyrighted title of the table content.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        normative_status:
            Type: str
            Unit: dimensionless
            Meaning: Normative or informative status from the audit inventory.
            Required: yes
            Default: none
            Valid range: normative or informative.
        implementation_status:
            Type: str
            Unit: dimensionless
            Meaning: Audit implementation status for the table row.
            Required: yes
            Default: implemented_as_data
            Valid range: ALLOWED_IMPLEMENTATION_STATUSES.
        records_key:
            Type: str
            Unit: dimensionless
            Meaning: Key in data/iso52017_reference_tables.json containing the records.
            Required: yes
            Default: none
            Valid range: Existing top-level key in the reference data file.

    Validation:
        - audit_id shall match a row in audit_inventory/table_inventory.csv.
        - implementation_status shall belong to the allowed audit vocabulary.

    Used by:
        - standard_core.tables.list_reference_tables
        - standard_core.tables.get_reference_table
    """

    audit_id: str
    table_number: str
    clause: str
    title: str
    normative_status: str
    implementation_status: str
    records_key: str


@dataclass(frozen=True)
class SymbolRecord:
    """
    Summary:
        Symbol and unit record extracted from ISO 52017-1 Clause 4.1.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 4.1
        Table/Equation: Symbols and units table
        Audit ID: TB-52017-002

    Fields:
        symbol:
            Type: str
            Unit: dimensionless
            Meaning: Symbol as normalized ASCII-friendly text.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        quantity:
            Type: str
            Unit: dimensionless
            Meaning: Short quantity label.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        unit:
            Type: str
            Unit: dimensionless
            Meaning: Unit string using package unit conventions.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        clause:
            Type: str
            Unit: dimensionless
            Meaning: Source clause.
            Required: yes
            Default: 4.1
            Valid range: Clause identifier.
        audit_id:
            Type: str
            Unit: dimensionless
            Meaning: Audit table identifier.
            Required: yes
            Default: TB-52017-002
            Valid range: Existing audit_id.

    Validation:
        - Unit strings shall be short metadata labels, not automatic conversion rules.
        - Duplicate symbols are allowed where the standard uses one symbol for multiple quantities.

    Used by:
        - standard_core.tables.lookup_symbol
        - tests/test_reference_data.py
    """

    symbol: str
    quantity: str
    unit: str
    clause: str
    audit_id: str


@dataclass(frozen=True)
class SubscriptRecord:
    """
    Summary:
        Subscript record extracted from ISO 52017-1 Clause 4.2.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 4.2
        Table/Equation: Subscripts table
        Audit ID: TB-52017-003

    Fields:
        subscript:
            Type: str
            Unit: dimensionless
            Meaning: Subscript token as normalized ASCII-friendly text.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        term:
            Type: str
            Unit: dimensionless
            Meaning: Short term represented by the subscript.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        clause:
            Type: str
            Unit: dimensionless
            Meaning: Source clause.
            Required: yes
            Default: 4.2
            Valid range: Clause identifier.
        audit_id:
            Type: str
            Unit: dimensionless
            Meaning: Audit table identifier.
            Required: yes
            Default: TB-52017-003
            Valid range: Existing audit_id.

    Validation:
        - Duplicate subscripts are allowed where the standard gives several meanings.
        - Records are metadata only and do not create calculation defaults.

    Used by:
        - standard_core.tables.lookup_subscript
        - tests/test_reference_data.py
    """

    subscript: str
    term: str
    clause: str
    audit_id: str


@dataclass(frozen=True)
class QuantityIORecord:
    """
    Summary:
        Input or output quantity metadata from ISO 52017-1 Table 2 or Table 3.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.1 or 6.3
        Table/Equation: Table 2 or Table 3
        Audit ID: TB-52017-004 or TB-52017-005

    Fields:
        name:
            Type: str
            Unit: dimensionless
            Meaning: Short quantity name.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        symbol:
            Type: str | None
            Unit: dimensionless
            Meaning: Normalized symbol identifier, if the table gives one.
            Required: no
            Default: none
            Valid range: Non-empty string or None.
        unit:
            Type: str
            Unit: dimensionless
            Meaning: Unit metadata string.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        validity_interval:
            Type: str
            Unit: dimensionless
            Meaning: Practical validity interval or application-specific marker.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        varying:
            Type: bool | None
            Unit: dimensionless
            Meaning: Whether the value may vary over time; None for general application-specific blocks.
            Required: no
            Default: none
            Valid range: True, False, or None.
        case:
            Type: str
            Unit: dimensionless
            Meaning: Calculation case where the quantity is input or output.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        clause:
            Type: str
            Unit: dimensionless
            Meaning: Source clause.
            Required: yes
            Default: none
            Valid range: Clause identifier.
        audit_id:
            Type: str
            Unit: dimensionless
            Meaning: Audit table identifier.
            Required: yes
            Default: none
            Valid range: TB-52017-004 or TB-52017-005.

    Validation:
        - Unit labels are not silently converted.
        - Applicability depends on the selected calculation problem.

    Used by:
        - standard_core.tables.list_output_quantities
        - standard_core.tables.list_input_quantities
    """

    name: str
    symbol: str | None
    unit: str
    validity_interval: str
    varying: bool | None
    case: str
    clause: str
    audit_id: str


@dataclass(frozen=True)
class EPBModuleRecord:
    """
    Summary:
        EPB module reference extracted from ISO 52017-1 Table 1.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: Introduction
        Table/Equation: Table 1
        Audit ID: TB-52017-001

    Fields:
        module_code:
            Type: str
            Unit: dimensionless
            Meaning: EPB module code.
            Required: yes
            Default: none
            Valid range: Mx-y style code.
        domain:
            Type: str
            Unit: dimensionless
            Meaning: EPB domain heading.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        submodule:
            Type: str
            Unit: dimensionless
            Meaning: EPB submodule number.
            Required: yes
            Default: none
            Valid range: Numeric string.
        role:
            Type: str
            Unit: dimensionless
            Meaning: Short role of ISO 52017-1 within the module.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        standard_reference:
            Type: str
            Unit: dimensionless
            Meaning: Source table reference.
            Required: yes
            Default: Table 1
            Valid range: Non-empty string.
        audit_id:
            Type: str
            Unit: dimensionless
            Meaning: Audit table identifier.
            Required: yes
            Default: TB-52017-001
            Valid range: Existing audit_id.

    Validation:
        - Module records are informative metadata only.
        - Module records shall not be used as national choices.

    Used by:
        - standard_core.tables.get_epb_module_references
    """

    module_code: str
    domain: str
    submodule: str
    role: str
    standard_reference: str
    audit_id: str


@dataclass(frozen=True)
class ReferenceTemplateRecord:
    """
    Summary:
        Annex A or Annex B reference-template metadata record.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: Annex A.2 or Annex B.2
        Table/Equation: Table A.1 or Table B.1
        Audit ID: TB-52017-006 or TB-52017-007

    Fields:
        audit_id:
            Type: str
            Unit: dimensionless
            Meaning: Audit table identifier.
            Required: yes
            Default: none
            Valid range: TB-52017-006 or TB-52017-007.
        table_number:
            Type: str
            Unit: dimensionless
            Meaning: Standard table number.
            Required: yes
            Default: none
            Valid range: Table A.1 or Table B.1.
        annex:
            Type: str
            Unit: dimensionless
            Meaning: Source annex.
            Required: yes
            Default: none
            Valid range: A or B.
        template_role:
            Type: str
            Unit: dimensionless
            Meaning: Short role of the template.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        contains_specific_choices:
            Type: bool
            Unit: dimensionless
            Meaning: Whether the table gives concrete reference choices in this standard.
            Required: yes
            Default: False
            Valid range: True or False.
        comment:
            Type: str
            Unit: dimensionless
            Meaning: Short implementation note.
            Required: yes
            Default: none
            Valid range: Non-empty string.

    Validation:
        - contains_specific_choices is False for both template records in v0.3.
        - The records are explanatory reference metadata, not calculation defaults.

    Used by:
        - standard_core.tables.get_reference_templates
    """

    audit_id: str
    table_number: str
    annex: str
    template_role: str
    contains_specific_choices: bool
    comment: str


def reference_data_path() -> Path:
    """
    Summary:
        Return the package path to the ISO 52017-1 reference-table JSON data file.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 4, 6, Annex A, Annex B
        Annex: A and B for template records
        Equation/Table: Tables and table-like reference data TB-52017-001 to TB-52017-007
        Audit ID: TB-52017-001 to TB-52017-007
        Normative status: mixed normative and informative reference data

    Mathematical form:
        Path(__file__).parents[1] / 'data' / REFERENCE_DATA_FILE

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function accepts no parameters.
            Valid range: Not applicable.
            Source: package runtime

    Returns:
        Type: pathlib.Path
        Unit: dimensionless
        Meaning: Absolute path to data/iso52017_reference_tables.json.

    Assumptions:
        - The standard_package folder structure is unchanged.

    Sign convention:
        - No heat-flow sign convention is applied.

    Unit convention:
        - No unit conversion is performed.

    Applicability:
        - Use when loading implemented_as_data table metadata.

    Limitations:
        - The file contains short metadata records only, not full reproduced standard text.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> reference_data_path().name
        'iso52017_reference_tables.json'

    Tests:
        Unit tests:
            - tests/test_reference_data.py::test_reference_data_file_exists
        Validation cases:
            - None; validation remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return Path(__file__).resolve().parents[1] / "data" / REFERENCE_DATA_FILE


def load_reference_data() -> dict[str, Any]:
    """
    Summary:
        Load the structured ISO 52017-1 table and reference metadata JSON file.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 4, 6, Annex A, Annex B
        Annex: A and B for template records
        Equation/Table: Tables and table-like reference data TB-52017-001 to TB-52017-007
        Audit ID: TB-52017-001 to TB-52017-007
        Normative status: mixed normative and informative reference data

    Mathematical form:
        JSON file -> dictionary of metadata arrays

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function accepts no parameters.
            Valid range: Not applicable.
            Source: package runtime

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: Parsed reference-data payload.

    Assumptions:
        - The JSON file is UTF-8 encoded.
        - Records are intentionally short to avoid reproducing copyrighted standard text.

    Sign convention:
        - No heat-flow sign convention is applied.

    Unit convention:
        - Unit labels are metadata only; no conversion is performed.

    Applicability:
        - Use for table lookup, schema documentation, and audit reporting.

    Limitations:
        - Does not replace the original standard.

    Raises:
        FileNotFoundError: If the reference-data file is missing.
        json.JSONDecodeError: If the reference-data file is invalid JSON.

    Examples:
        >>> 'symbols' in load_reference_data()
        True

    Tests:
        Unit tests:
            - tests/test_reference_data.py::test_reference_data_file_exists
        Validation cases:
            - None; validation remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    with reference_data_path().open(encoding="utf-8") as handle:
        return json.load(handle)


def list_reference_tables() -> list[ReferenceTableRecord]:
    """
    Summary:
        List implemented ISO 52017-1 table metadata records.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: Introduction, 4.1, 4.2, 6.1, 6.3, Annex A.2, Annex B.2
        Annex: A and B where applicable
        Equation/Table: Table 1, symbols table, subscripts table, Table 2, Table 3, Table A.1, Table B.1
        Audit ID: TB-52017-001 to TB-52017-007
        Normative status: mixed normative and informative reference data

    Mathematical form:
        data['tables'] -> list[ReferenceTableRecord]

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function accepts no parameters.
            Valid range: Not applicable.
            Source: package runtime

    Returns:
        Type: list[ReferenceTableRecord]
        Unit: dimensionless
        Meaning: Table metadata records.

    Assumptions:
        - Table records are synchronized with audit_inventory/table_inventory.csv.

    Sign convention:
        - No heat-flow sign convention is applied.

    Unit convention:
        - No unit conversion is performed.

    Applicability:
        - Use to expose the v0.3 table inventory as structured data.

    Limitations:
        - Returns metadata, not complete copyrighted standard tables.

    Raises:
        FileNotFoundError: If reference data file is missing.

    Examples:
        >>> len(list_reference_tables())
        7

    Tests:
        Unit tests:
            - tests/test_reference_data.py::test_all_table_inventory_rows_are_structured_data
        Validation cases:
            - None; validation remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return [ReferenceTableRecord(**row) for row in load_reference_data()["tables"]]


def get_reference_table(audit_id: str) -> ReferenceTableRecord:
    """
    Summary:
        Get one ISO 52017-1 reference-table metadata record by audit identifier.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: Introduction, 4, 6, Annex A or Annex B depending on the audit_id
        Annex: A and B where applicable
        Equation/Table: Table inventory TB-52017-001 to TB-52017-007
        Audit ID: user-supplied audit_id
        Normative status: mixed normative and informative reference data

    Mathematical form:
        first(record for record.audit_id == audit_id)

    Parameters:
        audit_id:
            Type: str
            Unit: dimensionless
            Meaning: Table audit identifier.
            Valid range: TB-52017-001 to TB-52017-007.
            Source: audit_inventory/table_inventory.csv

    Returns:
        Type: ReferenceTableRecord
        Unit: dimensionless
        Meaning: Matching table metadata record.

    Assumptions:
        - audit_id values are unique.

    Sign convention:
        - No heat-flow sign convention is applied.

    Unit convention:
        - No unit conversion is performed.

    Applicability:
        - Use for traceable lookup of implemented table data blocks.

    Limitations:
        - Does not fetch the original table text from the standard.

    Raises:
        KeyError: If audit_id is not found.

    Examples:
        >>> get_reference_table('TB-52017-004').table_number
        'Table 2'

    Tests:
        Unit tests:
            - tests/test_reference_data.py::test_get_reference_table_by_audit_id
        Validation cases:
            - None; validation remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    for record in list_reference_tables():
        if record.audit_id == audit_id:
            return record
    raise KeyError(f"Unknown ISO 52017-1 table audit_id: {audit_id}")


def lookup_symbol(symbol: str) -> list[SymbolRecord]:
    """
    Summary:
        Return ISO 52017-1 Clause 4.1 symbol records matching a normalized symbol token.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 4.1
        Annex: None
        Equation/Table: Symbols and units table
        Audit ID: TB-52017-002
        Normative status: normative

    Mathematical form:
        filter(symbol_records, record.symbol == symbol)

    Parameters:
        symbol:
            Type: str
            Unit: dimensionless
            Meaning: Normalized symbol token, for example 'A', 'theta', 'Phi', or 'rho'.
            Valid range: Non-empty string.
            Source: user query or implementation documentation

    Returns:
        Type: list[SymbolRecord]
        Unit: dimensionless
        Meaning: Matching symbol records; duplicates are preserved.

    Assumptions:
        - Greek symbols are represented by normalized names in the data file.
        - Duplicate symbols can be valid and are returned as separate records.

    Sign convention:
        - No heat-flow sign convention is applied.

    Unit convention:
        - Unit labels are returned exactly as reference metadata; no unit conversion is performed.

    Applicability:
        - Use for documentation, schema generation, and traceability checks.

    Limitations:
        - This is a glossary lookup, not a dimensional-analysis engine.

    Raises:
        ValueError: If symbol is empty.

    Examples:
        >>> lookup_symbol('A')[0].unit
        'm2'

    Tests:
        Unit tests:
            - tests/test_reference_data.py::test_symbol_lookup_preserves_units_and_duplicates
        Validation cases:
            - None; validation remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not symbol:
        raise ValueError("symbol must be a non-empty string")
    return [SymbolRecord(**row) for row in load_reference_data()["symbols"] if row["symbol"] == symbol]


def lookup_subscript(subscript: str) -> list[SubscriptRecord]:
    """
    Summary:
        Return ISO 52017-1 Clause 4.2 subscript records matching a subscript token.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 4.2
        Annex: None
        Equation/Table: Subscripts table
        Audit ID: TB-52017-003
        Normative status: normative

    Mathematical form:
        filter(subscript_records, record.subscript == subscript)

    Parameters:
        subscript:
            Type: str
            Unit: dimensionless
            Meaning: Subscript token, for example 'op', 'mr', 'tb', or 'V'.
            Valid range: Non-empty string.
            Source: user query or implementation documentation

    Returns:
        Type: list[SubscriptRecord]
        Unit: dimensionless
        Meaning: Matching subscript records; duplicates are preserved.

    Assumptions:
        - Duplicate subscripts can be valid and are returned as separate records.

    Sign convention:
        - No heat-flow sign convention is applied.

    Unit convention:
        - No unit conversion is performed.

    Applicability:
        - Use for documentation, schema generation, and audit traceability.

    Limitations:
        - This is a glossary lookup, not a parser for standard symbols.

    Raises:
        ValueError: If subscript is empty.

    Examples:
        >>> lookup_subscript('op')[0].term
        'operative'

    Tests:
        Unit tests:
            - tests/test_reference_data.py::test_subscript_lookup
        Validation cases:
            - None; validation remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not subscript:
        raise ValueError("subscript must be a non-empty string")
    return [SubscriptRecord(**row) for row in load_reference_data()["subscripts"] if row["subscript"] == subscript]


def list_output_quantities() -> list[QuantityIORecord]:
    """
    Summary:
        List output quantity metadata from ISO 52017-1 Table 2.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.1
        Annex: None
        Equation/Table: Table 2
        Audit ID: TB-52017-004
        Normative status: normative

    Mathematical form:
        data['output_quantities'] -> list[QuantityIORecord]

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function accepts no parameters.
            Valid range: Not applicable.
            Source: package runtime

    Returns:
        Type: list[QuantityIORecord]
        Unit: dimensionless
        Meaning: Output quantity metadata records.

    Assumptions:
        - Practical ranges are kept as metadata labels and are not used as hard validation limits.

    Sign convention:
        - Heat-load sign convention remains defined by the equation kernels, not this metadata function.

    Unit convention:
        - Unit labels are returned as metadata only; no conversion is performed.

    Applicability:
        - Use for documentation, schema generation, and run report descriptions.

    Limitations:
        - Does not determine whether a quantity is output for a specific application-standard solver.

    Raises:
        FileNotFoundError: If reference data file is missing.

    Examples:
        >>> any(item.symbol == 'theta_int_op' for item in list_output_quantities())
        True

    Tests:
        Unit tests:
            - tests/test_reference_data.py::test_output_quantity_metadata
        Validation cases:
            - None; validation remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return [QuantityIORecord(**row) for row in load_reference_data()["output_quantities"]]


def list_input_quantities() -> list[QuantityIORecord]:
    """
    Summary:
        List input quantity metadata from ISO 52017-1 Table 3.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.3
        Annex: None
        Equation/Table: Table 3
        Audit ID: TB-52017-005
        Normative status: normative

    Mathematical form:
        data['input_quantities'] -> list[QuantityIORecord]

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function accepts no parameters.
            Valid range: Not applicable.
            Source: package runtime

    Returns:
        Type: list[QuantityIORecord]
        Unit: dimensionless
        Meaning: Input quantity metadata records.

    Assumptions:
        - Generic input blocks remain application-specific because ISO 52017-1 is a generic method standard.

    Sign convention:
        - No heat-flow sign convention is applied by this metadata function.

    Unit convention:
        - Unit labels are returned as metadata only; no conversion is performed.

    Applicability:
        - Use for documentation, schema generation, and input-interface traceability.

    Limitations:
        - Does not create a complete input schema for every possible application of ISO 52017-1.

    Raises:
        FileNotFoundError: If reference data file is missing.

    Examples:
        >>> any(item.name == 'Geometrical data' for item in list_input_quantities())
        True

    Tests:
        Unit tests:
            - tests/test_reference_data.py::test_input_quantity_metadata
        Validation cases:
            - None; validation remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return [QuantityIORecord(**row) for row in load_reference_data()["input_quantities"]]


def get_epb_module_references() -> list[EPBModuleRecord]:
    """
    Summary:
        List ISO 52017-1 EPB modular-structure references from Table 1.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: Introduction
        Annex: None
        Equation/Table: Table 1
        Audit ID: TB-52017-001
        Normative status: informative

    Mathematical form:
        data['epb_modules'] -> list[EPBModuleRecord]

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function accepts no parameters.
            Valid range: Not applicable.
            Source: package runtime

    Returns:
        Type: list[EPBModuleRecord]
        Unit: dimensionless
        Meaning: EPB module metadata records.

    Assumptions:
        - Module mapping is used for traceability only.

    Sign convention:
        - No heat-flow sign convention is applied.

    Unit convention:
        - No unit conversion is performed.

    Applicability:
        - Use to document where ISO 52017-1 sits in the EPB modular structure.

    Limitations:
        - This metadata does not select calculation methods or national choices.

    Raises:
        FileNotFoundError: If reference data file is missing.

    Examples:
        >>> any(item.module_code == 'M2-3' for item in get_epb_module_references())
        True

    Tests:
        Unit tests:
            - tests/test_reference_data.py::test_epb_module_metadata
        Validation cases:
            - None; validation remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return [EPBModuleRecord(**row) for row in load_reference_data()["epb_modules"]]


def get_reference_templates() -> list[ReferenceTemplateRecord]:
    """
    Summary:
        List Annex A and Annex B reference-template records.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: Annex A.2 and Annex B.2
        Annex: A and B
        Equation/Table: Table A.1 and Table B.1
        Audit ID: TB-52017-006 and TB-52017-007
        Normative status: normative template and informative default-choice template

    Mathematical form:
        data['reference_templates'] -> list[ReferenceTemplateRecord]

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function accepts no parameters.
            Valid range: Not applicable.
            Source: package runtime

    Returns:
        Type: list[ReferenceTemplateRecord]
        Unit: dimensionless
        Meaning: Annex reference-template metadata records.

    Assumptions:
        - The source standard keeps these tables for EPB uniformity and does not provide concrete reference choices.

    Sign convention:
        - No heat-flow sign convention is applied.

    Unit convention:
        - No unit conversion is performed.

    Applicability:
        - Use for final audit and documentation of national-choice placeholders.

    Limitations:
        - Does not generate a national or regional data sheet.

    Raises:
        FileNotFoundError: If reference data file is missing.

    Examples:
        >>> all(not item.contains_specific_choices for item in get_reference_templates())
        True

    Tests:
        Unit tests:
            - tests/test_reference_data.py::test_annex_reference_templates_have_no_specific_choices
        Validation cases:
            - None; validation remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return [ReferenceTemplateRecord(**row) for row in load_reference_data()["reference_templates"]]
