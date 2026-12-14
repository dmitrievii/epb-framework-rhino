"""Hourly internal-environment thermal-capacity helpers for ISO 52016-1 Clause 6.5.11."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause6511_hourly_internal_environment_capacity.json"


def _as_float(value: float, name: str) -> float:
    try:
        return float(value)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{name} must be numeric") from exc


def _as_non_negative_float(value: float, name: str) -> float:
    number = _as_float(value, name)
    if number < 0.0:
        raise ValueError(f"{name} must be greater than or equal to zero")
    return number


def load_hourly_internal_environment_capacity_metadata() -> dict[str, Any]:
    """
    Summary:
        Load traceability metadata for Clause 6.5.11 internal-environment thermal-capacity helpers.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.11
        Annex: A and B for input/default metadata
        Equation/Table: Equation (63), Tables A.17 and B.17
        Audit ID: ISO52016_CLAUSE_6511_METADATA
        Normative status: normative equation and template; informative default table

    Mathematical form:
        Read-only metadata lookup; no thermal-capacity calculation is performed.

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function takes no parameters.
            Valid range: not applicable
            Source: package data file

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless metadata
        Meaning: Metadata describing the implemented Clause 6.5.11 helper equation and table defaults.

    Assumptions:
        - The package data file is distributed with the generated package.
        - Metadata are short traceability descriptions and do not reproduce copyrighted standard text.

    Sign convention:
        - Not applicable; this function only loads metadata.

    Unit convention:
        - Units are stored as strings in the metadata file.

    Applicability:
        - Applies to audit/reporting uses of the v0.33 Clause 6.5.11 helper layer.

    Limitations:
        - Does not validate completeness against the full standard.

    Raises:
        FileNotFoundError: If the metadata file is missing.
        json.JSONDecodeError: If the metadata file is not valid JSON.

    Examples:
        >>> load_hourly_internal_environment_capacity_metadata()["clause"]
        '6.5.11'

    Tests:
        Unit tests:
            - tests/test_hourly_internal_environment_capacity.py::test_metadata_loads
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return json.loads(_data_path().read_text(encoding="utf-8"))


def internal_environment_thermal_capacity_63_j_k(
    areal_heat_capacity_air_and_furniture_j_m2k: float,
    useful_floor_area_m2: float,
) -> float:
    """
    Summary:
        Calculate the thermal capacity of the internal environment of a thermally conditioned zone.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.11
        Annex: A and B for the areal heat-capacity input/default metadata
        Equation/Table: Equation (63); Tables A.17 and B.17
        Audit ID: ISO52016_EQ_63
        Normative status: normative equation; informative default available in Table B.17

    Mathematical form:
        C_m,int,a,ztc = κ_m,int,a,ztc · A_use,ztc.

    Parameters:
        areal_heat_capacity_air_and_furniture_j_m2k:
            Type: float
            Unit: J/(m²·K)
            Meaning: Areal thermal capacity of air and furniture for the thermally conditioned zone.
            Valid range: >= 0 J/(m²·K)
            Source: Table A.17 template, Table B.17 default, national data sheet, or explicit input
        useful_floor_area_m2:
            Type: float
            Unit: m²
            Meaning: Useful floor area of the thermally conditioned zone.
            Valid range: >= 0 m²
            Source: Clause 6.4.3 geometry input/output

    Returns:
        Type: float
        Unit: J/K
        Meaning: Thermal capacity of the internal environment of the zone.

    Assumptions:
        - The areal heat capacity has already been selected explicitly by the caller.
        - Internal partitions are not added here; they are handled by the building-element node model.

    Sign convention:
        - Thermal capacity is non-negative and has no heat-flow sign convention.

    Unit convention:
        - Areal heat capacity is J/(m²·K); area is m²; result is J/K.

    Applicability:
        - Applies to the hourly calculation procedure for thermally conditioned zones.

    Limitations:
        - Does not derive the areal heat capacity from furniture, air volume, or material composition.
        - Does not silently apply the informative Table B.17 value.

    Raises:
        ValueError: If an input is negative or non-numeric.

    Examples:
        >>> internal_environment_thermal_capacity_63_j_k(10000.0, 50.0)
        500000.0

    Tests:
        Unit tests:
            - tests/test_hourly_internal_environment_capacity.py::test_equation_63_normal_case
            - tests/test_hourly_internal_environment_capacity.py::test_equation_63_zero_area_boundary
            - tests/test_hourly_internal_environment_capacity.py::test_equation_63_rejects_negative_inputs
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    kappa = _as_non_negative_float(
        areal_heat_capacity_air_and_furniture_j_m2k,
        "areal_heat_capacity_air_and_furniture_j_m2k",
    )
    area = _as_non_negative_float(useful_floor_area_m2, "useful_floor_area_m2")
    return kappa * area


def get_hourly_internal_environment_capacity_choice_tables() -> dict[str, Any]:
    """
    Summary:
        Return the Table A.17/B.17 metadata used by the Clause 6.5.11 capacity helper.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.11
        Annex: A and B
        Equation/Table: Tables A.17 and B.17
        Audit ID: ISO52016_TBL_A_17; ISO52016_TBL_B_17
        Normative status: normative template and informative default

    Mathematical form:
        Table metadata lookup for κ_m,int.

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function takes no parameters.
            Valid range: not applicable
            Source: package metadata

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless metadata
        Meaning: Short metadata and values for Tables A.17 and B.17.

    Assumptions:
        - Metadata are stored in the package data file.
        - The Table B.17 value is exposed, not applied automatically.

    Sign convention:
        - Not applicable to metadata lookup.

    Unit convention:
        - Table unit is J/(m²·K).

    Applicability:
        - Applies when a caller needs to inspect the input/default source for Equation (63).

    Limitations:
        - Does not select national or regional values.

    Raises:
        FileNotFoundError: If the metadata file is missing.
        json.JSONDecodeError: If the metadata file is invalid JSON.

    Examples:
        >>> get_hourly_internal_environment_capacity_choice_tables()["table_b_17"]["default_value_j_m2k"]
        10000.0

    Tests:
        Unit tests:
            - tests/test_hourly_internal_environment_capacity.py::test_table_b17_default_lookup
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    metadata = load_hourly_internal_environment_capacity_metadata()
    return metadata["choice_tables"]


def get_table_b17_default_areal_heat_capacity_air_furniture_j_m2k() -> float:
    """
    Summary:
        Return the informative Table B.17 default areal heat capacity of air and furniture.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.11
        Annex: B
        Equation/Table: Table B.17
        Audit ID: ISO52016_TBL_B_17
        Normative status: informative default

    Mathematical form:
        Return stored default value for κ_m,int.

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function takes no parameters.
            Valid range: not applicable
            Source: package metadata

    Returns:
        Type: float
        Unit: J/(m²·K)
        Meaning: Informative default areal heat capacity of air and furniture.

    Assumptions:
        - The caller explicitly requests the informative default.
        - The returned value is not a national legal choice.

    Sign convention:
        - Not applicable; returned value is non-negative.

    Unit convention:
        - Returned value is J/(m²·K).

    Applicability:
        - Applies where the user explicitly chooses the informative Table B.17 default.

    Limitations:
        - Does not replace a national data sheet or project-specific value.

    Raises:
        FileNotFoundError: If the metadata file is missing.
        json.JSONDecodeError: If the metadata file is invalid JSON.

    Examples:
        >>> get_table_b17_default_areal_heat_capacity_air_furniture_j_m2k()
        10000.0

    Tests:
        Unit tests:
            - tests/test_hourly_internal_environment_capacity.py::test_table_b17_default_lookup
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return float(get_hourly_internal_environment_capacity_choice_tables()["table_b_17"]["default_value_j_m2k"])


def summarize_hourly_internal_environment_capacity_6_5_11(input_data: dict[str, Any]) -> dict[str, Any]:
    """
    Summary:
        Run a small Clause 6.5.11 precheck calculation from explicit input data.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.11
        Annex: A and B for input/default metadata
        Equation/Table: Equation (63); Tables A.17 and B.17
        Audit ID: ISO52016_PROC_6511_PRECHECK
        Normative status: implementation wrapper around normative equation

    Mathematical form:
        Validate explicit inputs and evaluate C_m,int,a,ztc = κ_m,int,a,ztc · A_use,ztc.

    Parameters:
        input_data:
            Type: dict[str, Any]
            Unit: mixed JSON-compatible object
            Meaning: User-facing input block for the Clause 6.5.11 precheck.
            Valid range: Must include useful_floor_area_m2 and either explicit areal heat capacity or use_table_b17_default.
            Source: examples/minimal_case_example.json or user input file

    Returns:
        Type: dict[str, Any]
        Unit: mixed JSON-compatible object
        Meaning: Calculated capacity, selected input source, and traceability metadata.

    Assumptions:
        - The useful floor area has already been determined from Clause 6.4.3.
        - The areal heat capacity is either explicitly supplied or explicitly selected from Table B.17.

    Sign convention:
        - Thermal capacity is non-negative and has no heat-flow sign convention.

    Unit convention:
        - Input areal heat capacity is J/(m²·K); area is m²; output capacity is J/K.

    Applicability:
        - Applies to the hourly method internal-environment capacity of a thermally conditioned zone.

    Limitations:
        - Does not derive zone area or areal heat capacity from raw geometry/material data.
        - Does not silently apply Table B.17 unless use_table_b17_default is true.

    Raises:
        ValueError: If required keys are missing or invalid.

    Examples:
        >>> summarize_hourly_internal_environment_capacity_6_5_11({"use_table_b17_default": True, "useful_floor_area_m2": 50.0})["thermal_capacity_internal_environment_j_k"]
        500000.0

    Tests:
        Unit tests:
            - tests/test_hourly_internal_environment_capacity.py::test_summarize_uses_explicit_input
            - tests/test_hourly_internal_environment_capacity.py::test_summarize_requires_explicit_default_selection_or_value
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not isinstance(input_data, dict):
        raise ValueError("input_data must be an object")
    if "useful_floor_area_m2" not in input_data:
        raise ValueError("input_data must include useful_floor_area_m2")

    if input_data.get("use_table_b17_default") is True:
        kappa = get_table_b17_default_areal_heat_capacity_air_furniture_j_m2k()
        source = "Table B.17 informative default explicitly selected"
    elif "areal_heat_capacity_air_and_furniture_j_m2k" in input_data:
        kappa = _as_non_negative_float(
            input_data["areal_heat_capacity_air_and_furniture_j_m2k"],
            "areal_heat_capacity_air_and_furniture_j_m2k",
        )
        source = "explicit input"
    else:
        raise ValueError(
            "input_data must include areal_heat_capacity_air_and_furniture_j_m2k or set use_table_b17_default to true"
        )

    area = _as_non_negative_float(input_data["useful_floor_area_m2"], "useful_floor_area_m2")
    capacity = internal_environment_thermal_capacity_63_j_k(kappa, area)
    return {
        "clause": "6.5.11",
        "equation": "63",
        "audit_id": "ISO52016_EQ_63",
        "input_source": source,
        "areal_heat_capacity_air_and_furniture_j_m2k": kappa,
        "useful_floor_area_m2": area,
        "thermal_capacity_internal_environment_j_k": capacity,
        "implemented_status": "implemented",
        "limitations": [
            "Does not derive the areal heat capacity from raw material/furniture data.",
            "Does not silently apply Table B.17; explicit selection is required.",
        ],
    }
