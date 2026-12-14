"""Annex C reference-control scenario lookup helpers for ISO 52016-3."""

from __future__ import annotations

from pathlib import Path
import csv


def load_annex_c_records(data_filename: str, project_root: str | Path | None = None) -> list[dict[str, str]]:
    """
    Summary:
        Load an implemented Annex C reference-control scenario CSV table.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.7.2
        Annex: C
        Equation/Table: Tables C.1 to C.5
        Audit ID: ISO52016-3-ANNEX-C-LOAD
        Normative status: normative

    Mathematical form:
        Read a named Annex C CSV table and return each row as a string-valued mapping.

    Parameters:
        data_filename:
            Type: str
            Unit: filename
            Meaning: Annex C CSV filename in the package data directory.
            Valid range: annex_c_radiation_levels.csv or annex_c_state_positions.csv.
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
        Meaning: Annex C records as dictionaries keyed by CSV column names.

    Assumptions:
        - Implemented Annex C data are stored as UTF-8 CSV files.
        - Values are not converted unless a dedicated lookup function documents conversion.

    Sign convention:
        - Table signs are preserved exactly as entered from Annex C.

    Unit convention:
        - Table C.1 radiation-level thresholds are stored in klux.
        - Table C.2 to C.5 state fractions are dimensionless fractions.

    Applicability:
        - Applicable to audited Annex C reference-control scenario data for active solar shading or chromogenic glazing.

    Limitations:
        - This loader does not decide the state from hourly boundary conditions; it only loads tabulated reference data.

    Raises:
        FileNotFoundError: If the requested CSV table is missing.
        ValueError: If the filename is empty or is not an Annex C CSV file.

    Examples:
        >>> len(load_annex_c_records('annex_c_radiation_levels.csv'))
        12

    Tests:
        Unit tests:
            - tests/test_annex_c.py::test_annex_c_loader_rejects_invalid_filename
            - tests/test_annex_c.py::test_annex_c_radiation_table_lookup
        Validation cases:
            - none_in_v0_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not data_filename or not data_filename.startswith("annex_c_") or not data_filename.endswith(".csv"):
        raise ValueError("data_filename must be a non-empty Annex C CSV filename")
    root = Path(project_root) if project_root is not None else Path(__file__).resolve().parents[1]
    path = root / "data" / data_filename
    with path.open(newline="", encoding="utf-8") as handle:
        return list(csv.DictReader(handle))


def list_annex_c_radiation_levels(project_root: str | Path | None = None) -> list[dict[str, str]]:
    """
    Summary:
        Return Annex C Table C.1 low and high solar-radiation levels.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.7.2
        Annex: C
        Equation/Table: Table C.1
        Audit ID: ISO52016-3-TBL-C1
        Normative status: normative

    Mathematical form:
        Table lookup for daylight-illuminance thresholds by scenario, HC-mode, TINT-mode and RAD-mode.

    Parameters:
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Root folder containing data/annex_c_radiation_levels.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: list[dict[str, str]]
        Unit: dimensionless
        Meaning: Table C.1 rows with scenario identifiers and threshold columns in klux.

    Assumptions:
        - Scenario identifiers are preserved from Annex C Table C.1.
        - The table stores daylight illuminance, not irradiance.

    Sign convention:
        - Threshold values are non-negative daylight illuminance values.

    Unit convention:
        - Values are stored in klux as in Table C.1.
        - Conversion to irradiance is outside this lookup and uses Formula (2).

    Applicability:
        - Applicable to active solar shading or chromogenic glazing reference-control scenarios in Annex C.

    Limitations:
        - Does not cover actively ventilated cavity Table 34 rules.

    Raises:
        FileNotFoundError: If the Annex C radiation-level data file is missing.

    Examples:
        >>> get_annex_c_radiation_threshold_klux('ExRoChr-AUT-RES', 'CO', 'TV', 'RH')
        15.0

    Tests:
        Unit tests:
            - tests/test_annex_c.py::test_annex_c_radiation_table_lookup
        Validation cases:
            - none_in_v0_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return load_annex_c_records("annex_c_radiation_levels.csv", project_root)


def get_annex_c_radiation_threshold_klux(
    scenario_id: str,
    hc_mode: str,
    tint_mode: str,
    rad_mode: str,
    project_root: str | Path | None = None,
) -> float:
    """
    Summary:
        Return one Annex C Table C.1 daylight-illuminance threshold in klux.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.7.2
        Annex: C
        Equation/Table: Table C.1
        Audit ID: ISO52016-3-TBL-C1-LOOKUP
        Normative status: normative

    Mathematical form:
        threshold = TableC1[scenario_id, hc_mode, tint_mode, rad_mode]

    Parameters:
        scenario_id:
            Type: str
            Unit: dimensionless
            Meaning: Annex C scenario identifier such as ExRoChr-AUT-RES.
            Valid range: Scenario IDs listed in Table C.1.
            Source: Annex C Table C.1 / input schema
        hc_mode:
            Type: str
            Unit: dimensionless
            Meaning: Heating/cooling mode identifier.
            Valid range: NE or CO for the Table C.1 threshold columns.
            Source: Annex C Table C.1
        tint_mode:
            Type: str
            Unit: dimensionless
            Meaning: Operating-temperature tint mode identifier.
            Valid range: TH or TV for the Table C.1 threshold columns.
            Source: Annex C Table C.1
        rad_mode:
            Type: str
            Unit: dimensionless
            Meaning: Radiation level side of the threshold pair.
            Valid range: RL or RH.
            Source: Annex C Table C.1
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Root folder containing data/annex_c_radiation_levels.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: float
        Unit: klux
        Meaning: Daylight illuminance threshold for the selected scenario and mode combination.

    Assumptions:
        - Table C.1 threshold values are used directly as daylight illuminance in klux.
        - NE and CO mode combinations are the only threshold combinations printed in Table C.1.

    Sign convention:
        - Returned thresholds are positive daylight illuminance values.

    Unit convention:
        - The returned value is in klux.
        - No conversion to W/m2 is performed in this function.

    Applicability:
        - Applicable to selecting RAD-MODE low/high thresholds in Annex C reference control scenarios.

    Limitations:
        - Does not determine RAD-MODE from measured or calculated illuminance; it only returns the tabulated threshold.

    Raises:
        KeyError: If the scenario or mode combination is not in the implemented Table C.1 data.
        ValueError: If hc_mode, tint_mode or rad_mode is outside the Table C.1 column set.

    Examples:
        >>> get_annex_c_radiation_threshold_klux('ExVen-MOT-OFF', 'CO', 'TV', 'RL')
        17.5

    Tests:
        Unit tests:
            - tests/test_annex_c.py::test_annex_c_radiation_table_lookup
            - tests/test_annex_c.py::test_annex_c_invalid_lookups_raise
        Validation cases:
            - none_in_v0_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    hc = hc_mode.strip().lower()
    tint = tint_mode.strip().lower()
    rad = rad_mode.strip().lower()
    if hc not in {"ne", "co"} or tint not in {"th", "tv"} or rad not in {"rl", "rh"}:
        raise ValueError("Annex C Table C.1 supports hc_mode NE/CO, tint_mode TH/TV and rad_mode RL/RH")
    column = f"{hc}_{tint}_{rad}_klux"
    target = scenario_id.strip()
    for row in list_annex_c_radiation_levels(project_root):
        if row["scenario_id"] == target:
            return float(row[column])
    raise KeyError(f"Unknown Annex C Table C.1 scenario_id: {scenario_id!r}")


def list_annex_c_state_positions(project_root: str | Path | None = None) -> list[dict[str, str]]:
    """
    Summary:
        Return flattened Annex C Tables C.2 to C.5 reference state-position data.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.7.2
        Annex: C
        Equation/Table: Tables C.2 to C.5
        Audit ID: ISO52016-3-TBL-C2-C5
        Normative status: normative

    Mathematical form:
        Return rows keyed by table number, state number and control mode.

    Parameters:
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Root folder containing data/annex_c_state_positions.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: list[dict[str, str]]
        Unit: dimensionless
        Meaning: Flattened state-position rows with fractions and state-extension numbers.

    Assumptions:
        - Manual and automated columns from each Annex C table are represented as separate rows.
        - Occupied-awake rows are implemented; table comments on unoccupied handling are retained in rule columns.

    Sign convention:
        - Fraction and correction signs are preserved from the source tables.

    Unit convention:
        - Fractions are dimensionless.
        - State extension numbers are dimensionless integers stored as strings in the CSV file.

    Applicability:
        - Applicable to Annex C reference scenarios for active solar shading and chromogenic glazing.

    Limitations:
        - Does not execute the full hourly control-state transition logic.

    Raises:
        FileNotFoundError: If the Annex C state-position data file is missing.

    Examples:
        >>> len(list_annex_c_state_positions())
        184

    Tests:
        Unit tests:
            - tests/test_annex_c.py::test_annex_c_state_positions_have_expected_count
            - tests/test_annex_c.py::test_annex_c_state_position_lookup
        Validation cases:
            - none_in_v0_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return load_annex_c_records("annex_c_state_positions.csv", project_root)


def resolve_annex_c_state_table(
    element_family: str,
    space_category: str,
    project_root: str | Path | None = None,
) -> str:
    """
    Summary:
        Resolve which Annex C state-position table applies to an element family and space category.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.7.2
        Annex: C
        Equation/Table: Tables C.2 to C.5
        Audit ID: ISO52016-3-ANNEX-C-TABLE-RESOLVE
        Normative status: normative

    Mathematical form:
        table_number = f(element_family, space_category) using the Annex C table headings.

    Parameters:
        element_family:
            Type: str
            Unit: dimensionless
            Meaning: Adaptive element family used in Annex C.
            Valid range: external_or_integrated_roller_or_chromogenic or external_or_integrated_venetian.
            Source: Annex C table headings / input schema
        space_category:
            Type: str
            Unit: dimensionless
            Meaning: Space category used in Annex C.
            Valid range: residential or office.
            Source: Annex C table headings / input schema
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Root folder containing data/annex_c_state_positions.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: str
        Unit: dimensionless
        Meaning: Annex C table number, e.g. Table C.3.

    Assumptions:
        - Only the four Annex C state-position table combinations are implemented.
        - Office is used for non-residential office-space scenarios as printed in Annex C.

    Sign convention:
        - Not applicable; table selection is categorical.

    Unit convention:
        - No physical unit conversion is performed.

    Applicability:
        - Applicable before selecting a state-position row from Tables C.2 to C.5.

    Limitations:
        - Does not cover internal roller blinds or actively ventilated cavity rules.

    Raises:
        KeyError: If no Annex C state table matches the requested combination.

    Examples:
        >>> resolve_annex_c_state_table('external_or_integrated_venetian', 'office')
        'Table C.5'

    Tests:
        Unit tests:
            - tests/test_annex_c.py::test_annex_c_resolve_state_table
        Validation cases:
            - none_in_v0_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    family = element_family.strip()
    space = space_category.strip()
    for row in list_annex_c_state_positions(project_root):
        if row["element_family"] == family and row["space_category"] == space:
            return row["table_number"]
    raise KeyError(f"No Annex C state-position table for element_family={element_family!r}, space_category={space_category!r}")


def get_annex_c_state_position(
    table_number: str,
    control_mode: str,
    state_number: int,
    project_root: str | Path | None = None,
) -> dict[str, str]:
    """
    Summary:
        Return one Annex C state-position row by table, control mode and state number.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.7.2
        Annex: C
        Equation/Table: Tables C.2 to C.5
        Audit ID: ISO52016-3-TBL-C2-C5-LOOKUP
        Normative status: normative

    Mathematical form:
        row = TableC[table_number, control_mode, state_number]

    Parameters:
        table_number:
            Type: str
            Unit: dimensionless
            Meaning: Annex C table number to query.
            Valid range: Table C.2, Table C.3, Table C.4 or Table C.5.
            Source: Annex C table headings / resolve_annex_c_state_table
        control_mode:
            Type: str
            Unit: dimensionless
            Meaning: Control column group from the Annex C state-position tables.
            Valid range: manual or automated.
            Source: Annex C Tables C.2 to C.5
        state_number:
            Type: int
            Unit: dimensionless
            Meaning: State number assigned in Annex C and Figure 2.
            Valid range: 1 to 23.
            Source: Annex C Tables C.2 to C.5
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Root folder containing data/annex_c_state_positions.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: dict[str, str]
        Unit: dimensionless
        Meaning: Matching state-position row with state identifier, fraction, correction and extension number.

    Assumptions:
        - Occupied-awake rows are selected; unoccupied handling is reported in the row rule columns.
        - Manual and automated table columns are represented as separate rows.

    Sign convention:
        - Fraction and correction signs are preserved from Annex C.

    Unit convention:
        - Fractions are dimensionless and state numbers are dimensionless.

    Applicability:
        - Applicable to audited Annex C state-position lookups for active solar shading and chromogenic glazing.

    Limitations:
        - Does not evaluate DAY-MODE, HC-MODE, TINT-MODE, RAD-MODE, GLARE-MODE or DAYL-MODE from hourly inputs.

    Raises:
        KeyError: If the requested row is not present.
        ValueError: If state_number is outside 1 to 23 or control_mode is invalid.

    Examples:
        >>> get_annex_c_state_position('Table C.3', 'automated', 19)['state_extension_number_for_extended_part']
        '3'

    Tests:
        Unit tests:
            - tests/test_annex_c.py::test_annex_c_state_position_lookup
            - tests/test_annex_c.py::test_annex_c_invalid_lookups_raise
        Validation cases:
            - none_in_v0_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if control_mode not in {"manual", "automated"}:
        raise ValueError("control_mode must be 'manual' or 'automated'")
    if not 1 <= int(state_number) <= 23:
        raise ValueError("state_number must be between 1 and 23")
    target_table = table_number.strip()
    target_state = str(int(state_number))
    for row in list_annex_c_state_positions(project_root):
        if row["table_number"] == target_table and row["control_mode"] == control_mode and row["state_number"] == target_state:
            return row
    raise KeyError(f"No Annex C state-position row for table={table_number!r}, control_mode={control_mode!r}, state_number={state_number!r}")


def corrected_extended_fraction(
    fraction_extended_by_rule: float,
    occupant_correction_fraction: float,
) -> float:
    """
    Summary:
        Combine an Annex C by-rule extension fraction with its occupant correction fraction.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.6 and 6.8.7.2
        Annex: C
        Equation/Table: Tables C.2 to C.5
        Audit ID: ISO52016-3-ANNEX-C-CORRECTED-FRACTION
        Normative status: normative

    Mathematical form:
        corrected_fraction = fraction_extended_by_rule + occupant_correction_fraction

    Parameters:
        fraction_extended_by_rule:
            Type: float
            Unit: dimensionless fraction
            Meaning: Fraction extended by rule from Annex C table data.
            Valid range: Values printed in Tables C.2 to C.5; not restricted to physical 0 to 1 bounds.
            Source: Annex C Tables C.2 to C.5
        occupant_correction_fraction:
            Type: float
            Unit: dimensionless fraction
            Meaning: Manual deviating-occupant or automated occupant-intervention correction from Annex C.
            Valid range: Values printed in Tables C.2 to C.5; can be negative.
            Source: Annex C Tables C.2 to C.5

    Returns:
        Type: float
        Unit: dimensionless fraction
        Meaning: Algebraic sum of the table fraction and correction.

    Assumptions:
        - The correction column is applied algebraically to the fraction-extended-by-rule column.
        - Values are not clamped because Annex C footnotes state that statistical fractions need not be physically possible.

    Sign convention:
        - Positive corrections increase the by-rule extension fraction.
        - Negative corrections decrease the by-rule extension fraction.

    Unit convention:
        - Inputs and output are dimensionless fractions.

    Applicability:
        - Applicable to the reference-control scenario scaffolding where the package reports corrected Annex C fractions.

    Limitations:
        - This is not a full occupant behaviour model and does not execute hourly state persistence rules.

    Raises:
        TypeError: If either input cannot be converted to float by Python.

    Examples:
        >>> corrected_extended_fraction(1.0, -0.2)
        0.8

    Tests:
        Unit tests:
            - tests/test_annex_c.py::test_corrected_extended_fraction_does_not_clamp
        Validation cases:
            - none_in_v0_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return float(fraction_extended_by_rule) + float(occupant_correction_fraction)
