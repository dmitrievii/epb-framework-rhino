"""Small dependency-free JSON schema validator for package examples."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any


_TYPE_MAP = {
    "object": dict,
    "array": list,
    "string": str,
    "number": (int, float),
    "integer": int,
    "boolean": bool,
}


def load_json_file(file_path: str | Path) -> dict[str, Any]:
    """
    Summary:
        Load a JSON object from a file path.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.3
        Annex: None
        Equation/Table: Table 3 input data interface
        Audit ID: TB-52017-005
        Normative status: normative

    Mathematical form:
        file_path -> parsed JSON object

    Parameters:
        file_path:
            Type: str | pathlib.Path
            Unit: dimensionless
            Meaning: Path to a JSON file.
            Valid range: Existing readable JSON object file.
            Source: user input or package example

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: Parsed JSON object.

    Assumptions:
        - The file contains a JSON object, not a scalar or top-level list.

    Sign convention:
        - No heat-flow sign convention is applied.

    Unit convention:
        - No unit conversion is performed.

    Applicability:
        - Use for package runner inputs and schema files.

    Limitations:
        - This is not a full JSON Schema implementation.

    Raises:
        ValueError: If the JSON root is not an object.
        FileNotFoundError: If the file path does not exist.
        json.JSONDecodeError: If the file is not valid JSON.

    Examples:
        >>> isinstance(load_json_file('examples/minimal_case_example.json'), dict)
        True

    Tests:
        Unit tests:
            - tests/test_schemas.py::test_example_validates_against_schema
        Validation cases:
            - None for v0.1

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    path = Path(file_path)
    data = json.loads(path.read_text(encoding="utf-8"))
    if not isinstance(data, dict):
        raise ValueError(f"JSON root must be an object: {path}")
    return data


def validate_minimal_case_data(data: dict[str, Any], schema: dict[str, Any]) -> list[str]:
    """
    Summary:
        Validate minimal audit-case input data against the package JSON schema subset.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.3
        Annex: None
        Equation/Table: Table 3 input data interface
        Audit ID: TB-52017-005
        Normative status: normative

    Mathematical form:
        required-field and simple-type checks over a JSON object

    Parameters:
        data:
            Type: dict[str, Any]
            Unit: dimensionless
            Meaning: Candidate user input data.
            Valid range: JSON object.
            Source: user input or package example
        schema:
            Type: dict[str, Any]
            Unit: dimensionless
            Meaning: Minimal schema object using type, required, properties, enum, minimum and maximum keywords.
            Valid range: JSON object.
            Source: schemas/minimal_case.schema.json

    Returns:
        Type: list[str]
        Unit: dimensionless
        Meaning: Validation error messages; empty list means pass.

    Assumptions:
        - Only the schema keywords used by this package are required.
        - Additional properties are permitted unless the schema explicitly disables them.

    Sign convention:
        - No heat-flow sign convention is applied.

    Unit convention:
        - No unit conversion is performed.

    Applicability:
        - Use for v0.1 audit-placeholder case validation.

    Limitations:
        - This is a minimal validator, not a complete Draft 2020-12 JSON Schema engine.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> validate_minimal_case_data({'schema_version': '0.1', 'case_id': 'x', 'model': 'audit_inventory_only'}, {'type': 'object'})
        []

    Tests:
        Unit tests:
            - tests/test_schemas.py::test_example_validates_against_schema
        Validation cases:
            - None for v0.1

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    errors: list[str] = []

    def _validate(value: Any, subschema: dict[str, Any], path: str) -> None:
        expected_type = subschema.get("type")
        if expected_type:
            py_type = _TYPE_MAP.get(expected_type)
            if py_type is not None:
                if expected_type == "number" and isinstance(value, bool):
                    errors.append(f"{path}: expected number, got bool")
                    return
                if expected_type == "integer" and isinstance(value, bool):
                    errors.append(f"{path}: expected integer, got bool")
                    return
                if not isinstance(value, py_type):
                    errors.append(f"{path}: expected {expected_type}, got {type(value).__name__}")
                    return
        if "enum" in subschema and value not in subschema["enum"]:
            errors.append(f"{path}: value {value!r} not in enum {subschema['enum']!r}")
        if isinstance(value, (int, float)) and not isinstance(value, bool):
            if "minimum" in subschema and value < subschema["minimum"]:
                errors.append(f"{path}: value {value} below minimum {subschema['minimum']}")
            if "maximum" in subschema and value > subschema["maximum"]:
                errors.append(f"{path}: value {value} above maximum {subschema['maximum']}")
        if isinstance(value, dict):
            required = subschema.get("required", [])
            for key in required:
                if key not in value:
                    errors.append(f"{path}.{key}: missing required field")
            properties = subschema.get("properties", {})
            for key, child_schema in properties.items():
                if key in value:
                    _validate(value[key], child_schema, f"{path}.{key}")
            if subschema.get("additionalProperties") is False:
                allowed = set(properties)
                for key in value:
                    if key not in allowed:
                        errors.append(f"{path}.{key}: additional property not allowed")
        if isinstance(value, list) and "items" in subschema:
            for index, item in enumerate(value):
                _validate(item, subschema["items"], f"{path}[{index}]")

    _validate(data, schema, "$")
    return errors


def validate_json_file_against_schema(data_file_path: str | Path, schema_file_path: str | Path) -> list[str]:
    """
    Summary:
        Validate a JSON input file against the package minimal schema file.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.3
        Annex: None
        Equation/Table: Table 3 input data interface
        Audit ID: TB-52017-005
        Normative status: normative

    Mathematical form:
        load(data_file) + load(schema_file) -> validation errors

    Parameters:
        data_file_path:
            Type: str | pathlib.Path
            Unit: dimensionless
            Meaning: Path to a user-facing input JSON file.
            Valid range: Existing readable JSON object file.
            Source: user input or package example
        schema_file_path:
            Type: str | pathlib.Path
            Unit: dimensionless
            Meaning: Path to the matching JSON schema file.
            Valid range: Existing readable JSON object file.
            Source: package schema

    Returns:
        Type: list[str]
        Unit: dimensionless
        Meaning: Validation error messages; empty list means pass.

    Assumptions:
        - The schema uses only the supported keyword subset.

    Sign convention:
        - No heat-flow sign convention is applied.

    Unit convention:
        - No unit conversion is performed.

    Applicability:
        - Use before executing run_case.py.

    Limitations:
        - This is not a complete JSON Schema validator.

    Raises:
        ValueError: If either JSON root is not an object.
        FileNotFoundError: If an input path does not exist.
        json.JSONDecodeError: If a file is not valid JSON.

    Examples:
        >>> validate_json_file_against_schema('examples/minimal_case_example.json', 'schemas/minimal_case.schema.json')
        []

    Tests:
        Unit tests:
            - tests/test_schemas.py::test_example_validates_against_schema
        Validation cases:
            - None for v0.1

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    data = load_json_file(data_file_path)
    schema = load_json_file(schema_file_path)
    return validate_minimal_case_data(data, schema)
