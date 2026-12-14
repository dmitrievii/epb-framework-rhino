"""Actively ventilated cavity default-control rules from ISO 52016-3 Table 34."""

from __future__ import annotations

from pathlib import Path
import csv
from typing import Any

_VALID_DAY_MODES = {"DA", "NI"}
_VALID_HC_MODES = {"HE", "CO"}
_VALID_RAD_MODES = {"RL", "RH", "ANY"}
_VALID_HEAT_FLOW_MODES = {"HFLIN", "HFLOUT", "ANY"}
_VALID_AVF_MODES = {"AVF-IE", "AVF-EI", "AVF-II", "AVF-EE"}


def list_avf_default_rules(project_root: str | Path | None = None) -> list[dict[str, str]]:
    """
    Summary:
        Load the implemented Table 34 default rules for actively ventilated cavity control.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.7.3
        Annex: none
        Equation/Table: Table 34
        Audit ID: ISO52016-3-TBL-034
        Normative status: normative

    Mathematical form:
        Read the flattened Table 34 rule table with DAY-MODE, HC-MODE, RAD-MODE and HFLW-MODE keys.

    Parameters:
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Root folder containing data/avf_default_rules.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: list[dict[str, str]]
        Unit: dimensionless
        Meaning: Table 34 rule records with candidate AVF modes and source metadata.

    Assumptions:
        - The CSV table is a traceable flattened representation of Table 34, not a copied reproduction of surrounding standard text.
        - ANY is used internally for cells printed as not applicable or not specified in Table 34.

    Sign convention:
        - HFLIN means inward heat-flow direction and HFLOUT means outward heat-flow direction.

    Unit convention:
        - All fields are symbolic dimensionless identifiers.
        - No airflow-rate unit conversion is performed.

    Applicability:
        - Applicable only to the default basic scheme for adaptive envelope elements with actively ventilated cavities.

    Limitations:
        - The rules return candidate AVF modes; choosing between alternatives requires ISO 52016-1 ventilation-air path context.
        - The function does not calculate cavity airflow, temperatures, or thermal/solar properties.

    Raises:
        FileNotFoundError: If data/avf_default_rules.csv is missing.
        csv.Error: If the CSV file cannot be parsed.

    Examples:
        >>> len(list_avf_default_rules()) >= 8
        True

    Tests:
        Unit tests:
            - tests/test_ventilated_cavity_table34.py::test_list_avf_default_rules_loads_table34_data
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    root = Path(project_root) if project_root is not None else Path(__file__).resolve().parents[1]
    path = root / "data" / "avf_default_rules.csv"
    with path.open(newline="", encoding="utf-8") as handle:
        return list(csv.DictReader(handle))


def lookup_avf_default_rule(
    day_mode: str,
    hc_mode: str,
    rad_mode: str | None = None,
    heat_flow_mode: str | None = None,
    project_root: str | Path | None = None,
) -> dict[str, Any]:
    """
    Summary:
        Return the unique Table 34 actively ventilated cavity rule for a control-mode combination.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.7.3
        Annex: none
        Equation/Table: Table 34
        Audit ID: ISO52016-3-TBL-034-LOOKUP
        Normative status: normative

    Mathematical form:
        rule = Table34[DAY-MODE, HC-MODE, RAD-MODE or ANY, HFLW-MODE or ANY].

    Parameters:
        day_mode:
            Type: str
            Unit: dimensionless
            Meaning: Daytime or night-time mode identifier.
            Valid range: DA or NI.
            Source: Table 22 / Table 24 / caller
        hc_mode:
            Type: str
            Unit: dimensionless
            Meaning: Heating or cooling mode identifier.
            Valid range: HE or CO for Table 34.
            Source: Table 22 / Table 25 / caller
        rad_mode:
            Type: str | None
            Unit: dimensionless
            Meaning: Solar-radiation mode identifier when Table 34 distinguishes RL and RH.
            Valid range: RL, RH or None when not applicable.
            Source: Table 22 / Table 27 / caller
        heat_flow_mode:
            Type: str | None
            Unit: dimensionless
            Meaning: Heat-flow direction mode when Table 34 distinguishes inward and outward flow.
            Valid range: HFLIN, HFLOUT or None when not applicable.
            Source: Table 22 / Table 31 / caller
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Root folder containing data/avf_default_rules.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: Unique Table 34 rule with parsed candidate_avf_modes and traceability metadata.

    Assumptions:
        - NE is not covered by Table 34 and is therefore not silently mapped to HE or CO.
        - Missing RAD-MODE or HFLW-MODE values are treated as ANY only where Table 34 itself does not distinguish that mode.
        - Candidate AVF modes are alternatives, not additive simultaneous modes.

    Sign convention:
        - HFLIN means inward heat flow and HFLOUT means outward heat flow.
        - The function does not infer heat-flow direction from temperatures.

    Unit convention:
        - Mode identifiers are dimensionless.
        - No airflow-rate units are handled by this rule lookup.

    Applicability:
        - Applicable to the Table 34 default basic scheme for actively ventilated cavity control.

    Limitations:
        - This lookup does not choose one candidate AVF mode when Table 34 gives alternatives.
        - The final AVF-mode choice needs ventilation-air path information from ISO 52016-1 or an explicit input choice.

    Raises:
        ValueError: If supplied mode identifiers are outside the implemented Table 34 vocabulary or required disambiguating modes are missing.
        KeyError: If Table 34 has no unique rule for the supplied combination.

    Examples:
        >>> lookup_avf_default_rule('DA', 'HE', 'RH')['candidate_avf_modes']
        ['AVF-EI', 'AVF-II']

    Tests:
        Unit tests:
            - tests/test_ventilated_cavity_table34.py::test_lookup_avf_default_rule_day_heating_high_radiation
            - tests/test_ventilated_cavity_table34.py::test_lookup_avf_default_rule_requires_heat_flow_when_needed
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    day = _normalize_day_mode(day_mode)
    hc = _normalize_hc_mode(hc_mode)
    rad = _normalize_optional_mode(rad_mode, _VALID_RAD_MODES, "rad_mode")
    hflow = _normalize_optional_mode(heat_flow_mode, _VALID_HEAT_FLOW_MODES, "heat_flow_mode")

    matches: list[dict[str, str]] = []
    for row in list_avf_default_rules(project_root):
        if row["day_mode"] != day or row["hc_mode"] != hc:
            continue
        if not _rule_mode_matches(row["rad_mode"], rad):
            continue
        if not _rule_mode_matches(row["heat_flow_mode"], hflow):
            continue
        matches.append(row)
    if len(matches) == 1:
        return _enrich_avf_rule(matches[0])
    if len(matches) > 1:
        raise ValueError(
            "Table 34 lookup is ambiguous for the supplied modes; provide rad_mode and/or heat_flow_mode "
            "where the table distinguishes alternatives"
        )
    if heat_flow_mode is None:
        split_by_heat_flow = [
            row for row in list_avf_default_rules(project_root)
            if row["day_mode"] == day
            and row["hc_mode"] == hc
            and _rule_mode_matches(row["rad_mode"], rad)
            and row["heat_flow_mode"] in {"HFLIN", "HFLOUT"}
        ]
        if split_by_heat_flow:
            raise ValueError("heat_flow_mode is required for this Table 34 condition")
    if rad_mode is None:
        split_by_radiation = [
            row for row in list_avf_default_rules(project_root)
            if row["day_mode"] == day
            and row["hc_mode"] == hc
            and row["rad_mode"] in {"RL", "RH"}
            and _rule_mode_matches(row["heat_flow_mode"], hflow)
        ]
        if split_by_radiation:
            raise ValueError("rad_mode is required for this Table 34 condition")
    raise KeyError(f"No Table 34 AVF default rule for modes day={day}, hc={hc}, rad={rad}, heat_flow={hflow}")


def select_avf_mode_from_table34(
    day_mode: str,
    hc_mode: str,
    rad_mode: str | None = None,
    heat_flow_mode: str | None = None,
    preferred_avf_mode: str | None = None,
    project_root: str | Path | None = None,
) -> dict[str, Any]:
    """
    Summary:
        Resolve a Table 34 rule and optionally validate an explicitly selected AVF mode against its candidate modes.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.7.3
        Annex: none
        Equation/Table: Table 34
        Audit ID: ISO52016-3-PROC-020
        Normative status: normative

    Mathematical form:
        candidates = Table34[DAY, HC, RAD, HFLW]; selected = preferred_avf_mode if preferred_avf_mode is one of candidates, else unresolved.

    Parameters:
        day_mode:
            Type: str
            Unit: dimensionless
            Meaning: Daytime or night-time mode identifier.
            Valid range: DA or NI.
            Source: Table 22 / Table 24 / caller
        hc_mode:
            Type: str
            Unit: dimensionless
            Meaning: Heating or cooling mode identifier.
            Valid range: HE or CO.
            Source: Table 22 / Table 25 / caller
        rad_mode:
            Type: str | None
            Unit: dimensionless
            Meaning: Solar-radiation mode identifier when distinguished by Table 34.
            Valid range: RL, RH or None when not applicable.
            Source: Table 22 / Table 27 / caller
        heat_flow_mode:
            Type: str | None
            Unit: dimensionless
            Meaning: Heat-flow direction mode when distinguished by Table 34.
            Valid range: HFLIN, HFLOUT or None when not applicable.
            Source: Table 22 / Table 31 / caller
        preferred_avf_mode:
            Type: str | None
            Unit: dimensionless
            Meaning: Explicit AVF mode selected from the Table 34 candidates using ventilation-air path context.
            Valid range: AVF-IE, AVF-EI, AVF-II, AVF-EE or None.
            Source: ISO 52016-1 ventilation path decision or explicit user input
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Root folder containing data/avf_default_rules.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: Table 34 rule, candidate modes, selected mode if explicitly provided, and selection status.

    Assumptions:
        - Table 34 alternatives are not resolved silently.
        - A preferred AVF mode represents an explicit external decision about whether zone ventilation air is supplied, extracted or circulated through the cavity.

    Sign convention:
        - HFLIN means inward heat flow and HFLOUT means outward heat flow.
        - AVF direction identifiers are preserved as symbolic strings.

    Unit convention:
        - All inputs and outputs are symbolic dimensionless identifiers.
        - Airflow-rate units are outside this selection helper.

    Applicability:
        - Applicable to Table 34 default-control rules for actively ventilated cavity envelope elements.

    Limitations:
        - This helper does not calculate air flow rates, natural ventilation pressure differences, or ISO 15099/ISO 52022-3 thermal-optical properties.
        - Without preferred_avf_mode the result intentionally remains unresolved rather than applying a hidden default.

    Raises:
        ValueError: If preferred_avf_mode is not a valid AVF identifier or is not one of the Table 34 candidates.
        KeyError: If no unique Table 34 rule exists for the supplied mode combination.

    Examples:
        >>> select_avf_mode_from_table34('DA', 'CO', 'RH', preferred_avf_mode='AVF-EE')['selected_avf_mode']
        'AVF-EE'

    Tests:
        Unit tests:
            - tests/test_ventilated_cavity_table34.py::test_select_avf_mode_requires_explicit_preference_for_final_mode
            - tests/test_ventilated_cavity_table34.py::test_select_avf_mode_rejects_non_candidate_mode
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    rule = lookup_avf_default_rule(day_mode, hc_mode, rad_mode, heat_flow_mode, project_root)
    candidates = list(rule["candidate_avf_modes"])
    result: dict[str, Any] = {
        "rule": rule,
        "candidate_avf_modes": candidates,
        "selected_avf_mode": None,
        "selection_status": "requires_explicit_preferred_avf_mode_from_iso52016_1_air_path_context",
    }
    if preferred_avf_mode is None:
        return result
    preferred = preferred_avf_mode.strip().upper()
    if preferred not in _VALID_AVF_MODES:
        raise ValueError("preferred_avf_mode must be one of AVF-IE, AVF-EI, AVF-II or AVF-EE")
    if preferred not in candidates:
        raise ValueError(f"preferred_avf_mode {preferred!r} is not one of the Table 34 candidate modes {candidates}")
    result["selected_avf_mode"] = preferred
    result["selection_status"] = "selected_from_explicit_preferred_avf_mode"
    return result


def _normalize_day_mode(value: str) -> str:
    value_upper = value.strip().upper()
    if value_upper not in _VALID_DAY_MODES:
        raise ValueError("day_mode must be DA or NI")
    return value_upper


def _normalize_hc_mode(value: str) -> str:
    value_upper = value.strip().upper()
    if value_upper not in _VALID_HC_MODES:
        raise ValueError("hc_mode must be HE or CO for Table 34")
    return value_upper


def _normalize_optional_mode(value: str | None, allowed: set[str], name: str) -> str:
    if value is None or value == "":
        return "ANY"
    value_upper = value.strip().upper()
    if value_upper not in allowed:
        raise ValueError(f"{name} must be one of {sorted(allowed)}")
    return value_upper


def _rule_mode_matches(rule_value: str, supplied_value: str) -> bool:
    return rule_value == "ANY" or rule_value == supplied_value


def _enrich_avf_rule(row: dict[str, str]) -> dict[str, Any]:
    enriched: dict[str, Any] = dict(row)
    enriched["candidate_avf_modes"] = [item.strip() for item in row["candidate_avf_modes"].split("|") if item.strip()]
    return enriched

_VALID_TABLE19_AVF_MODES = {"AVF_BUF", "AVF_IE", "AVF_EI", "AVF_II", "AVF_EE"}
_VALID_AVF_TYPES = {"AVF_NAT", "AVF_HYB", "AVF_MECH"}
_AIR_FLOW_DIRECTIONS = {
    "AVF_BUF": "no_cavity_ventilation",
    "AVF_IE": "internal_to_external",
    "AVF_EI": "external_to_internal",
    "AVF_II": "internal_to_internal",
    "AVF_EE": "external_to_external",
}


def define_ventilation_state(
    state_number: int,
    description: str,
    ventilation_type_identifier: str,
    ventilation_mode_identifier: str,
    mechanical_air_flow_rate_m3_s: float | None = None,
    inner_opening_area_m2: float | None = None,
    outer_opening_area_m2: float | None = None,
    natural_opening_description: str | None = None,
) -> dict[str, Any]:
    """
    Summary:
        Define one ventilation-related state for an actively ventilated cavity adaptive envelope element.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.4.3.3.1
        Annex: none
        Equation/Table: Tables 19 and 20, ventilation-state setup procedure
        Audit ID: ISO52016-3-PROC-004
        Normative status: normative

    Mathematical form:
        vest = f(Nvest index, AVF_Type, AVF_Mode, optional mechanical qV, optional natural-opening metadata).

    Parameters:
        state_number:
            Type: int
            Unit: dimensionless
            Meaning: Sequential ventilation-related state number.
            Valid range: integer >= 1
            Source: input/state registry
        description:
            Type: str
            Unit: dimensionless
            Meaning: User-facing description of the ventilation-related state.
            Valid range: non-empty string
            Source: input/state registry
        ventilation_type_identifier:
            Type: str
            Unit: dimensionless
            Meaning: Ventilation type identifier from Table 20.
            Valid range: AVF_NAT, AVF_HYB or AVF_MECH
            Source: ISO 52016-3 Table 20 / input
        ventilation_mode_identifier:
            Type: str
            Unit: dimensionless
            Meaning: Ventilation mode identifier from Table 19.
            Valid range: AVF_BUF, AVF_IE, AVF_EI, AVF_II or AVF_EE; hyphen aliases are accepted and normalized.
            Source: ISO 52016-3 Table 19 / input
        mechanical_air_flow_rate_m3_s:
            Type: float | None
            Unit: m3/s
            Meaning: Explicit controlled air-flow rate for mechanical or hybrid ventilation states.
            Valid range: >= 0 when supplied; required for AVF_MECH and AVF_HYB except buffer states may be 0
            Source: input / ventilation-system interface
        inner_opening_area_m2:
            Type: float | None
            Unit: m2
            Meaning: Optional representative opening area on the inner skin for natural or hybrid states.
            Valid range: >= 0 when supplied
            Source: input / ISO 15099 or M2-8 interface
        outer_opening_area_m2:
            Type: float | None
            Unit: m2
            Meaning: Optional representative opening area on the outer skin for natural or hybrid states.
            Valid range: >= 0 when supplied
            Source: input / ISO 15099 or M2-8 interface
        natural_opening_description:
            Type: str | None
            Unit: dimensionless
            Meaning: Optional textual trace of the natural-ventilation opening configuration.
            Valid range: non-empty string or None
            Source: input / ISO 15099 or M2-8 interface

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: Normalized ventilation-state record with airflow status and traceability metadata.

    Assumptions:
        - This function represents the state metadata only; it does not calculate natural ventilation air-flow rate.
        - For natural ventilation, opening geometry is stored as an external-reference interface to ISO 15099 or module M2-8.
        - For mechanical ventilation, the air-flow rate is an explicit input value.

    Sign convention:
        - AVF_IE means internal-to-external air-flow direction.
        - AVF_EI means external-to-internal air-flow direction.
        - Positive mechanical_air_flow_rate_m3_s denotes magnitude in the stated AVF mode direction.

    Unit convention:
        - Air-flow rate is m3/s.
        - Opening areas are m2.
        - Identifiers are dimensionless strings.

    Applicability:
        - Applicable to the ventilation-state representation layer for adaptive building envelope elements with actively ventilated cavities.

    Limitations:
        - The function does not compute pressure differences, buoyancy, wind-driven flow, cavity temperatures or thermo-optical properties.
        - It does not decide the Table 34 control mode; use select_avf_mode_from_table34 for reference-control candidate selection.

    Raises:
        ValueError: If identifiers, state number, descriptions, airflow rates or opening areas are invalid or insufficient for the selected ventilation type.

    Examples:
        >>> define_ventilation_state(1, 'mechanical exhaust', 'AVF_MECH', 'AVF_IE', mechanical_air_flow_rate_m3_s=0.02)['air_flow_direction']
        'internal_to_external'

    Tests:
        Unit tests:
            - tests/test_ventilated_cavity_state_setup.py::test_define_mechanical_ventilation_state
            - tests/test_ventilated_cavity_state_setup.py::test_define_natural_ventilation_state_requires_opening_metadata
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not isinstance(state_number, int) or state_number < 1:
        raise ValueError("state_number must be an integer >= 1")
    if not str(description).strip():
        raise ValueError("description must be a non-empty string")
    avf_type = _normalize_avf_type_identifier(ventilation_type_identifier)
    avf_mode = _normalize_table19_avf_mode_identifier(ventilation_mode_identifier)
    mechanical_flow = _validate_optional_non_negative_float(mechanical_air_flow_rate_m3_s, "mechanical_air_flow_rate_m3_s")
    inner_opening = _validate_optional_non_negative_float(inner_opening_area_m2, "inner_opening_area_m2")
    outer_opening = _validate_optional_non_negative_float(outer_opening_area_m2, "outer_opening_area_m2")
    has_opening_areas = inner_opening is not None and outer_opening is not None
    has_opening_description = bool(natural_opening_description and natural_opening_description.strip())
    has_natural_metadata = has_opening_areas or has_opening_description

    if avf_mode == "AVF_BUF" and mechanical_flow not in (None, 0.0):
        raise ValueError("AVF_BUF represents no cavity ventilation; mechanical_air_flow_rate_m3_s must be omitted or 0")
    if avf_type == "AVF_MECH" and mechanical_flow is None:
        raise ValueError("AVF_MECH states require mechanical_air_flow_rate_m3_s")
    if avf_type == "AVF_NAT" and not has_natural_metadata:
        raise ValueError("AVF_NAT states require opening areas or a natural_opening_description")
    if avf_type == "AVF_HYB":
        if mechanical_flow is None:
            raise ValueError("AVF_HYB states require mechanical_air_flow_rate_m3_s for the mechanical component")
        if not has_natural_metadata:
            raise ValueError("AVF_HYB states require opening areas or a natural_opening_description for the natural component")

    if avf_type == "AVF_MECH":
        airflow_status = "mechanical_air_flow_rate_specified"
    elif avf_type == "AVF_NAT":
        airflow_status = "natural_air_flow_rate_external_reference_required_iso15099_or_m2_8"
    else:
        airflow_status = "hybrid_state_partly_specified_natural_component_external_reference_required"
    if avf_mode == "AVF_BUF":
        airflow_status = "buffer_mode_no_cavity_ventilation"

    return {
        "ventilation_state_id": f"vest_{state_number:03d}_{avf_type}_{avf_mode}",
        "state_number": state_number,
        "description": str(description).strip(),
        "ventilation_type_identifier": avf_type,
        "ventilation_mode_identifier": avf_mode,
        "ventilation_mode_identifier_table34_alias": _table34_alias_from_table19_mode(avf_mode),
        "air_flow_direction": _AIR_FLOW_DIRECTIONS[avf_mode],
        "mechanical_air_flow_rate_m3_s": mechanical_flow,
        "inner_opening_area_m2": inner_opening,
        "outer_opening_area_m2": outer_opening,
        "natural_opening_description": natural_opening_description.strip() if natural_opening_description else None,
        "airflow_status": airflow_status,
        "source_clause": "6.4.3.3.1",
        "source_tables": ["Table 19", "Table 20"],
        "audit_id": "ISO52016-3-PROC-004",
    }


def validate_ventilation_state_registry(
    ventilation_states: list[dict[str, Any]],
    expected_number_of_ventilation_states: int | None = None,
) -> dict[str, Any]:
    """
    Summary:
        Validate a registry of ventilation-related states for an actively ventilated cavity element.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.4.3.3.1
        Annex: none
        Equation/Table: Tables 19 and 20, Nvest state registry procedure
        Audit ID: ISO52016-3-PROC-004-REGISTRY
        Normative status: normative

    Mathematical form:
        Nvest = count(unique ventilation_state_id); state_numbers must be unique and sequentially traceable.

    Parameters:
        ventilation_states:
            Type: list[dict[str, Any]]
            Unit: dimensionless
            Meaning: Ventilation-state records returned by define_ventilation_state.
            Valid range: non-empty list with unique state_number and ventilation_state_id values
            Source: input/state registry
        expected_number_of_ventilation_states:
            Type: int | None
            Unit: dimensionless
            Meaning: Optional declared Nvest value to compare with the registry count.
            Valid range: integer >= 1 or None
            Source: input/state registry

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: Registry validation result with Nvest count, identifiers and implemented/external-reference status flags.

    Assumptions:
        - Ventilation-state records have already been normalized by define_ventilation_state.
        - The registry describes one adaptive envelope element or one independently controlled section.

    Sign convention:
        - Air-flow direction identifiers keep the sign convention embedded in Table 19 modes.
        - No heat-flow sign convention is evaluated here.

    Unit convention:
        - Nvest and state numbers are dimensionless integers.
        - Mechanical air-flow rates remain m3/s where supplied.

    Applicability:
        - Applicable to the input/state-registry layer before hourly control or detailed thermal-optical calculations.

    Limitations:
        - The validation does not check whether product hardware can realize a state.
        - It does not calculate natural ventilation air-flow rates or detailed thermal properties.

    Raises:
        ValueError: If the registry is empty, contains duplicate identifiers or conflicts with expected_number_of_ventilation_states.

    Examples:
        >>> st = define_ventilation_state(1, 'exhaust', 'AVF_MECH', 'AVF_IE', mechanical_air_flow_rate_m3_s=0.01)
        >>> validate_ventilation_state_registry([st])['number_of_ventilation_states']
        1

    Tests:
        Unit tests:
            - tests/test_ventilated_cavity_state_setup.py::test_validate_ventilation_state_registry
            - tests/test_ventilated_cavity_state_setup.py::test_validate_ventilation_state_registry_rejects_duplicates
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not ventilation_states:
        raise ValueError("ventilation_states must contain at least one state")
    if expected_number_of_ventilation_states is not None:
        if not isinstance(expected_number_of_ventilation_states, int) or expected_number_of_ventilation_states < 1:
            raise ValueError("expected_number_of_ventilation_states must be an integer >= 1 when supplied")
        if len(ventilation_states) != expected_number_of_ventilation_states:
            raise ValueError("expected_number_of_ventilation_states does not match the registry length")
    ids = [str(state.get("ventilation_state_id", "")) for state in ventilation_states]
    numbers = [int(state.get("state_number", 0)) for state in ventilation_states]
    if any(not item for item in ids):
        raise ValueError("all ventilation states must have ventilation_state_id")
    if len(set(ids)) != len(ids):
        raise ValueError("ventilation_state_id values must be unique")
    if len(set(numbers)) != len(numbers):
        raise ValueError("state_number values must be unique")
    unresolved_natural_components = [
        state["ventilation_state_id"] for state in ventilation_states
        if "external_reference_required" in str(state.get("airflow_status", ""))
    ]
    return {
        "number_of_ventilation_states": len(ventilation_states),
        "ventilation_state_ids": ids,
        "state_numbers": numbers,
        "has_external_reference_required_airflow_components": bool(unresolved_natural_components),
        "external_reference_required_state_ids": unresolved_natural_components,
        "status": "valid_ventilation_state_registry",
        "audit_id": "ISO52016-3-PROC-004-REGISTRY",
    }


def build_combined_state_id_with_ventilation(base_state_id: str, ventilation_state_id: str) -> str:
    """
    Summary:
        Build a combined adaptive-state identifier by adding the ventilation-related state dimension.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.4.3.3.1
        Annex: none
        Equation/Table: ventilation-related state dimension procedure
        Audit ID: ISO52016-3-PROC-004-COMBINED-STATE
        Normative status: normative

    Mathematical form:
        st = base_state_id + "__" + vest.

    Parameters:
        base_state_id:
            Type: str
            Unit: dimensionless
            Meaning: Existing adaptive-element state identifier from shading/chromogenic dimensions.
            Valid range: non-empty string
            Source: Table 18 / Annex C / input state registry
        ventilation_state_id:
            Type: str
            Unit: dimensionless
            Meaning: Ventilation-related state identifier returned by define_ventilation_state.
            Valid range: non-empty string beginning with vest_
            Source: Clause 6.4.3.3.1 ventilation-state registry

    Returns:
        Type: str
        Unit: dimensionless
        Meaning: Combined unique state identifier including the ventilated-cavity state dimension.

    Assumptions:
        - The base state and ventilation state are independently traceable registry entries.
        - Combining identifiers does not imply that thermal or solar properties have been calculated.

    Sign convention:
        - No numerical sign convention is applied.
        - Directional meaning remains in the ventilation_state_id metadata.

    Unit convention:
        - Identifiers are dimensionless strings.
        - No unit conversion is performed.

    Applicability:
        - Applicable when an actively ventilated cavity adds an extra state dimension to a dynamic solar-shading or chromogenic base state.

    Limitations:
        - This function does not verify physical compatibility between the base state and ventilation state.
        - It does not produce U, g or τV properties for the combined state.

    Raises:
        ValueError: If either identifier is empty or malformed.

    Examples:
        >>> build_combined_state_id_with_ventilation('st_primary_extended', 'vest_001_AVF_MECH_AVF_IE')
        'st_primary_extended__vest_001_AVF_MECH_AVF_IE'

    Tests:
        Unit tests:
            - tests/test_ventilated_cavity_state_setup.py::test_build_combined_state_id_with_ventilation
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    base = str(base_state_id).strip()
    vest = str(ventilation_state_id).strip()
    if not base:
        raise ValueError("base_state_id must be a non-empty string")
    if not vest.startswith("vest_"):
        raise ValueError("ventilation_state_id must be a non-empty string beginning with 'vest_'")
    return f"{base}__{vest}"


def _normalize_avf_type_identifier(value: str) -> str:
    normalized = value.strip().upper().replace("-", "_")
    if normalized not in _VALID_AVF_TYPES:
        raise ValueError("ventilation_type_identifier must be AVF_NAT, AVF_HYB or AVF_MECH")
    return normalized


def _normalize_table19_avf_mode_identifier(value: str) -> str:
    normalized = value.strip().upper().replace("-", "_")
    if normalized not in _VALID_TABLE19_AVF_MODES:
        raise ValueError("ventilation_mode_identifier must be one of AVF_BUF, AVF_IE, AVF_EI, AVF_II or AVF_EE")
    return normalized


def _table34_alias_from_table19_mode(value: str) -> str | None:
    if value == "AVF_BUF":
        return None
    return value.replace("_", "-")


def _validate_optional_non_negative_float(value: float | None, name: str) -> float | None:
    if value is None:
        return None
    value_float = float(value)
    if value_float < 0:
        raise ValueError(f"{name} must be non-negative")
    return value_float
