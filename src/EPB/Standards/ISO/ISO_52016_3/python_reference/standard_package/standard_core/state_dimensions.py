"""State-dimension metadata for ISO 52016-3 Table 18."""

from __future__ import annotations

from pathlib import Path
import csv
from typing import Any


def _root(project_root: str | Path | None = None) -> Path:
    return Path(project_root) if project_root is not None else Path(__file__).resolve().parents[1]


def load_state_dimension_records(data_filename: str, project_root: str | Path | None = None) -> list[dict[str, str]]:
    """
    Summary:
        Load an audited ISO 52016-3 state-dimension CSV file.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.4.3.1
        Annex: none / Annex C linkage where applicable
        Equation/Table: Table 18 and Annex C state-extension note
        Audit ID: ISO52016-3-TBL-018-LOAD
        Normative status: normative

    Mathematical form:
        Read a named CSV table and return each state-dimension record as a dictionary.

    Parameters:
        data_filename:
            Type: str
            Unit: filename
            Meaning: CSV filename in the package data directory.
            Valid range: shading_state_dimensions.csv or annex_c_state_extension_mapping.csv.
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
        Meaning: State-dimension or state-extension records keyed by CSV column names.

    Assumptions:
        - Metadata values are stored as UTF-8 CSV.
        - Numeric values remain strings until a dedicated lookup function documents conversion.

    Sign convention:
        - Not applicable; this loader does not calculate signed heat flow or state fractions.

    Unit convention:
        - Textual units and identifiers are preserved as stored.
        - No implicit unit conversion is performed.

    Applicability:
        - Applicable to the implemented metadata support for Table 18 dynamic-solar-shading state dimensions.

    Limitations:
        - This loader does not decide whether a product can technically realize a listed intermediate state.

    Raises:
        ValueError: If data_filename is empty, not a CSV file, or not an implemented state-dimension CSV filename.
        FileNotFoundError: If the requested CSV file is missing.

    Examples:
        >>> len(load_state_dimension_records('shading_state_dimensions.csv'))
        4

    Tests:
        Unit tests:
            - tests/test_state_dimension_table18.py::test_load_state_dimension_records
        Validation cases:
            - none_in_v0_11

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    allowed = {"shading_state_dimensions.csv", "annex_c_state_extension_mapping.csv"}
    if not data_filename or not data_filename.endswith(".csv") or data_filename not in allowed:
        raise ValueError(f"data_filename must be one of {sorted(allowed)}")
    path = _root(project_root) / "data" / data_filename
    with path.open(newline="", encoding="utf-8") as handle:
        return list(csv.DictReader(handle))


def list_shading_state_dimensions(project_root: str | Path | None = None) -> list[dict[str, str]]:
    """
    Summary:
        Return ISO 52016-3 Table 18 dynamic-solar-shading state dimensions.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.4.3.1
        Annex: none
        Equation/Table: Table 18
        Audit ID: ISO52016-3-TBL-018-LIST
        Normative status: normative

    Mathematical form:
        Return the implemented Table 18 rows for primary, secondary and tertiary state dimensions.

    Parameters:
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Package root containing data/shading_state_dimensions.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: list[dict[str, str]]
        Unit: dimensionless
        Meaning: Table 18 state-dimension records.

    Assumptions:
        - Table 18 is treated as state-registry metadata, not as a numerical calculation table.
        - Examples are represented as concise identifiers rather than reproduced standard text.

    Sign convention:
        - More closed or more covered states are not assigned a sign; they are symbolic states.

    Unit convention:
        - State dimensions and state identifiers are dimensionless.

    Applicability:
        - Applicable to simplified adaptive building envelope elements with dynamic solar shading.

    Limitations:
        - Does not provide product-specific numbers of available intermediate states.

    Raises:
        FileNotFoundError: If the Table 18 data file is missing.

    Examples:
        >>> [row['dimension_id'] for row in list_shading_state_dimensions()][0]
        'primary'

    Tests:
        Unit tests:
            - tests/test_state_dimension_table18.py::test_list_and_get_table18_dimensions
        Validation cases:
            - none_in_v0_11

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return load_state_dimension_records("shading_state_dimensions.csv", project_root)


def get_shading_state_dimension(dimension_id: str, project_root: str | Path | None = None) -> dict[str, str]:
    """
    Summary:
        Return one ISO 52016-3 Table 18 state-dimension row.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.4.3.1
        Annex: none
        Equation/Table: Table 18
        Audit ID: ISO52016-3-TBL-018-LOOKUP
        Normative status: normative

    Mathematical form:
        Select the row where row.dimension_id equals the requested state-dimension identifier.

    Parameters:
        dimension_id:
            Type: str
            Unit: dimensionless
            Meaning: State dimension identifier.
            Valid range: primary, secondary_option_1, secondary_option_2 or tertiary.
            Source: Table 18 metadata registry
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Package root containing data/shading_state_dimensions.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: dict[str, str]
        Unit: dimensionless
        Meaning: Matching Table 18 state-dimension record.

    Assumptions:
        - The package identifier normalizes the printed dimension labels into machine-safe values.
        - Whitespace in the requested identifier is ignored at both ends.

    Sign convention:
        - State-dimension labels are symbolic and do not define a positive or negative sign.

    Unit convention:
        - Returned data are dimensionless metadata strings.

    Applicability:
        - Applicable when validating or documenting a state registry for dynamic solar shading.

    Limitations:
        - Does not infer missing state dimensions from a product description.

    Raises:
        KeyError: If dimension_id is not present in the Table 18 registry.

    Examples:
        >>> get_shading_state_dimension('secondary_option_1')['combination_role']
        'optional_property_dimension'

    Tests:
        Unit tests:
            - tests/test_state_dimension_table18.py::test_list_and_get_table18_dimensions
        Validation cases:
            - none_in_v0_11

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    key = dimension_id.strip()
    for row in list_shading_state_dimensions(project_root):
        if row["dimension_id"] == key:
            return row
    raise KeyError(f"Unknown Table 18 dimension_id {dimension_id!r}")


def build_unique_state_id_from_dimensions(
    primary_state_id: str,
    secondary_option_1_state_id: str | None = None,
    secondary_option_2_state_id: str | None = None,
) -> str:
    """
    Summary:
        Build a unique combined state identifier from Table 18 state dimensions.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.4.3.1
        Annex: none
        Equation/Table: Table 18 and state-combination text preceding Table 18
        Audit ID: ISO52016-3-PROC-STATE-COMBINATION-ID
        Normative status: normative

    Mathematical form:
        st = ordered combination(primary, optional secondary option 1, optional secondary option 2).

    Parameters:
        primary_state_id:
            Type: str
            Unit: dimensionless
            Meaning: Identifier for the primary covering state.
            Valid range: Non-empty string chosen by the product/state registry.
            Source: Table 18 / user state registry
        secondary_option_1_state_id:
            Type: str | None
            Unit: dimensionless
            Meaning: Optional identifier for property-changing secondary state such as slat position.
            Valid range: Non-empty string or None.
            Source: Table 18 / user state registry
        secondary_option_2_state_id:
            Type: str | None
            Unit: dimensionless
            Meaning: Optional identifier for a secondary solar-shading component covering state.
            Valid range: Non-empty string or None.
            Source: Table 18 / user state registry

    Returns:
        Type: str
        Unit: dimensionless
        Meaning: Stable machine-readable combined state identifier.

    Assumptions:
        - The caller supplies product-specific state labels explicitly.
        - A tertiary combination is represented by including both secondary option identifiers.

    Sign convention:
        - No positive or negative convention applies to symbolic state identifiers.

    Unit convention:
        - State identifiers are dimensionless strings.

    Applicability:
        - Applicable to creating unique st identifiers for dynamic solar shading state registries.

    Limitations:
        - Does not check whether a product can physically achieve the supplied state combination.

    Raises:
        ValueError: If primary_state_id is empty or if an optional state identifier is an empty string.

    Examples:
        >>> build_unique_state_id_from_dimensions('fully_extended', 'slats_half_open')
        'primary=fully_extended|secondary_option_1=slats_half_open'

    Tests:
        Unit tests:
            - tests/test_state_dimension_table18.py::test_build_unique_state_id_from_dimensions
        Validation cases:
            - none_in_v0_11

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    primary = primary_state_id.strip()
    if not primary:
        raise ValueError("primary_state_id must be a non-empty string")
    parts = [("primary", primary)]
    for key, value in (("secondary_option_1", secondary_option_1_state_id), ("secondary_option_2", secondary_option_2_state_id)):
        if value is None:
            continue
        clean = value.strip()
        if not clean:
            raise ValueError(f"{key}_state_id must not be empty when provided")
        parts.append((key, clean))
    return "|".join(f"{key}={value}" for key, value in parts)


def validate_shading_state_registry(states: list[dict[str, Any]], project_root: str | Path | None = None) -> dict[str, Any]:
    """
    Summary:
        Validate a user-facing dynamic-solar-shading state registry against Table 18 dimensions.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.4.3.1 and 6.3.4
        Annex: none
        Equation/Table: Table 18 and Table 13 state registry concept
        Audit ID: ISO52016-3-PROC-TBL18-STATE-REGISTRY-VALIDATION
        Normative status: normative

    Mathematical form:
        For each state row, require a primary state, build a unique st identifier, and check uniqueness.

    Parameters:
        states:
            Type: list[dict[str, Any]]
            Unit: dimensionless
            Meaning: User state-registry entries containing primary_state_id and optional secondary states.
            Valid range: Non-empty list with unique combinations.
            Source: input schema / Table 13-style state registry
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Package root containing data/shading_state_dimensions.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: Validation result with is_valid, errors, warnings and combined_state_ids.

    Assumptions:
        - Product-specific state names are provided by the caller; the standard does not prescribe exact names.
        - Table 18 defines dimension categories, not the complete set of states for a product.

    Sign convention:
        - No signed physical quantity is calculated.

    Unit convention:
        - All state identifiers are dimensionless.

    Applicability:
        - Applicable before linking a user state registry to Annex C or another control scenario.

    Limitations:
        - Does not verify product technical feasibility or intermediate-state availability.

    Raises:
        ValueError: If states is empty or not a list.
        FileNotFoundError: If Table 18 metadata is missing.

    Examples:
        >>> validate_shading_state_registry([{'primary_state_id': 'retracted'}, {'primary_state_id': 'extended', 'secondary_option_1_state_id': 'slats_open'}])['is_valid']
        True

    Tests:
        Unit tests:
            - tests/test_state_dimension_table18.py::test_validate_shading_state_registry
        Validation cases:
            - none_in_v0_11

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not isinstance(states, list) or not states:
        raise ValueError("states must be a non-empty list")
    # Load once to fail early if the audit metadata file is missing.
    dimensions = {row["dimension_id"] for row in list_shading_state_dimensions(project_root)}
    required = {"primary"}
    if not required.issubset(dimensions):
        raise ValueError("Table 18 metadata is missing the primary dimension")
    errors: list[str] = []
    warnings: list[str] = []
    combined: list[str] = []
    seen: set[str] = set()
    for index, state in enumerate(states, start=1):
        try:
            combined_id = build_unique_state_id_from_dimensions(
                primary_state_id=str(state.get("primary_state_id", "")),
                secondary_option_1_state_id=state.get("secondary_option_1_state_id"),
                secondary_option_2_state_id=state.get("secondary_option_2_state_id"),
            )
        except ValueError as exc:
            errors.append(f"state[{index}]: {exc}")
            continue
        if combined_id in seen:
            errors.append(f"state[{index}]: duplicate combined state {combined_id}")
        seen.add(combined_id)
        combined.append(combined_id)
        if state.get("secondary_option_2_state_id") and not state.get("secondary_option_1_state_id"):
            warnings.append(f"state[{index}]: secondary option 2 is used without secondary option 1; Table 18 allows this, but product logic should justify it")
    return {"is_valid": not errors, "errors": errors, "warnings": warnings, "combined_state_ids": combined}


def list_annex_c_state_extension_mappings(project_root: str | Path | None = None) -> list[dict[str, str]]:
    """
    Summary:
        Return Annex C state-extension metadata linked to ISO 52016-3 Table 18 dimensions.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.4.3.1 and Annex C
        Annex: C
        Equation/Table: Table 18 and Tables C.2 to C.5 state-extension numbers
        Audit ID: ISO52016-3-ANNEX-C-TBL18-EXTENSION-LIST
        Normative status: normative

    Mathematical form:
        Return the mapping from Annex C state_extension_number to Table 18 dimension categories.

    Parameters:
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Package root containing data/annex_c_state_extension_mapping.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: list[dict[str, str]]
        Unit: dimensionless
        Meaning: State-extension mapping records for supported Annex C element families.

    Assumptions:
        - Annex C external/integrated venetian-blind extension numbers are interpreted as secondary option 1 slat-position states.
        - Roller/chromogenic scenarios have no secondary state variation.

    Sign convention:
        - Slat angles are non-negative descriptive values, not signed heat-flow quantities.

    Unit convention:
        - Slat-angle values, where present, are stored in degrees.

    Applicability:
        - Applicable to Annex C Tables C.2 to C.5 state-position results already implemented in the package.

    Limitations:
        - Internal-blind manual-control exceptions are not part of the external/integrated Annex C tables implemented here.

    Raises:
        FileNotFoundError: If the state-extension mapping CSV file is missing.

    Examples:
        >>> len(list_annex_c_state_extension_mappings()) >= 4
        True

    Tests:
        Unit tests:
            - tests/test_state_dimension_table18.py::test_annex_c_state_extension_mapping
        Validation cases:
            - none_in_v0_11

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return load_state_dimension_records("annex_c_state_extension_mapping.csv", project_root)


def get_annex_c_state_extension_mapping(
    element_family: str,
    state_extension_number: int,
    project_root: str | Path | None = None,
) -> dict[str, str]:
    """
    Summary:
        Return the Table 18 interpretation of an Annex C state-extension number.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.4.3.1 and Annex C
        Annex: C
        Equation/Table: Table 18 and Tables C.2 to C.5 state-extension numbers
        Audit ID: ISO52016-3-ANNEX-C-TBL18-EXTENSION-LOOKUP
        Normative status: normative

    Mathematical form:
        mapping = extension_mapping[element_family, state_extension_number].

    Parameters:
        element_family:
            Type: str
            Unit: dimensionless
            Meaning: Annex C element family used by existing state-position lookup logic.
            Valid range: external_or_integrated_roller_or_chromogenic or external_or_integrated_venetian.
            Source: Annex C / package schema
        state_extension_number:
            Type: int
            Unit: dimensionless
            Meaning: State-extension number returned by Annex C Tables C.2 to C.5.
            Valid range: 1 for roller/chromogenic, 1 to 3 for external/integrated venetian blinds.
            Source: Annex C Tables C.2 to C.5
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Package root containing the Annex C state-extension mapping CSV.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: dict[str, str]
        Unit: dimensionless
        Meaning: Mapping row describing the Table 18 dimension and optional slat angle.

    Assumptions:
        - Element-family names follow the package's Annex C resolver identifiers.
        - State-extension numbers are those already extracted from Annex C tables.

    Sign convention:
        - No signed heat-flow convention applies.

    Unit convention:
        - Slat-angle metadata are in degrees where available.

    Applicability:
        - Applicable when explaining or post-processing Annex C state-position lookup results.

    Limitations:
        - Does not add additional state-extension numbers beyond those printed in Annex C.

    Raises:
        KeyError: If the element-family and extension-number combination is not implemented.
        ValueError: If state_extension_number is less than 1.

    Examples:
        >>> get_annex_c_state_extension_mapping('external_or_integrated_venetian', 2)['extension_description']
        'slats half open'

    Tests:
        Unit tests:
            - tests/test_state_dimension_table18.py::test_annex_c_state_extension_mapping
        Validation cases:
            - none_in_v0_11

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if state_extension_number < 1:
        raise ValueError("state_extension_number must be >= 1")
    family = element_family.strip()
    number = str(int(state_extension_number))
    for row in list_annex_c_state_extension_mappings(project_root):
        if row["element_family"] == family and row["state_extension_number"] == number:
            return row
    raise KeyError(f"No Annex C state-extension mapping for {element_family!r}, {state_extension_number!r}")


def describe_annex_c_state_position_dimensions(
    annex_c_state_position: dict[str, Any],
    element_family: str,
    project_root: str | Path | None = None,
) -> dict[str, Any]:
    """
    Summary:
        Add Table 18 state-dimension interpretation to an Annex C state-position lookup row.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.4.3.1 and 6.8.7.2
        Annex: C
        Equation/Table: Table 18 and Tables C.2 to C.5
        Audit ID: ISO52016-3-PROC-ANNEX-C-TBL18-DESCRIBE
        Normative status: normative

    Mathematical form:
        enriched_state = AnnexCStatePosition + Table18ExtensionMapping[state_extension_number].

    Parameters:
        annex_c_state_position:
            Type: dict[str, Any]
            Unit: dimensionless
            Meaning: State-position row returned by get_annex_c_state_position or lookup_reference_control_state.
            Valid range: Mapping containing state_extension_number or state_extension_number_for_extended_part.
            Source: standard_core.annex_c / standard_core.reference_scenarios
        element_family:
            Type: str
            Unit: dimensionless
            Meaning: Annex C element family used for the original state-position lookup.
            Valid range: external_or_integrated_roller_or_chromogenic or external_or_integrated_venetian.
            Source: Annex C / package schema
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Package root containing the state-extension mapping CSV.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: Original state-position data with state_dimension_metadata added.

    Assumptions:
        - The state-position row originates from the implemented Annex C data tables.
        - Missing extension metadata is treated as an input error rather than guessed.

    Sign convention:
        - Fraction signs and values are preserved from the original Annex C state-position row.

    Unit convention:
        - Slat-angle metadata are in degrees where available; fractions remain dimensionless.

    Applicability:
        - Applicable when reporting why a selected Annex C state corresponds to a Table 18 dimension.

    Limitations:
        - Does not alter the selected state fraction or perform hourly control-state transition logic.

    Raises:
        KeyError: If no supported extension-number key exists or the extension mapping is missing.
        ValueError: If the extension number cannot be parsed as an integer.

    Examples:
        >>> describe_annex_c_state_position_dimensions({'state_extension_number': '2'}, 'external_or_integrated_venetian')['state_dimension_metadata']['slat_angle_deg']
        '45'

    Tests:
        Unit tests:
            - tests/test_state_dimension_table18.py::test_describe_annex_c_state_position_dimensions
        Validation cases:
            - none_in_v0_11

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if "state_extension_number" in annex_c_state_position:
        raw_number = annex_c_state_position["state_extension_number"]
    elif "state_extension_number_for_extended_part" in annex_c_state_position:
        raw_number = annex_c_state_position["state_extension_number_for_extended_part"]
    else:
        raise KeyError("annex_c_state_position must include a state extension number")
    number = int(raw_number)
    mapping = get_annex_c_state_extension_mapping(element_family, number, project_root)
    enriched = dict(annex_c_state_position)
    enriched["state_dimension_metadata"] = mapping
    return enriched
