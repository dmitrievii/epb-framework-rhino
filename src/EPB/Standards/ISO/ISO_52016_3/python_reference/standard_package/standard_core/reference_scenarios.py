"""Reference-control scenario state logic for ISO 52016-3 Annex C."""

from __future__ import annotations

from pathlib import Path

from .annex_c import get_annex_c_state_position, resolve_annex_c_state_table
from .user_behaviour import apply_user_behaviour_approach_1

_MODE_INDEXES = {
    "day_mode": 0,
    "hc_mode": 1,
    "tint_mode": 2,
    "rad_mode": 3,
    "glare_mode": 4,
    "daylight_mode": 5,
}


def qualitative_state_from_table_32(
    hc_mode: str,
    tint_mode: str,
    rad_mode: str,
    glare_mode: str,
    daylight_mode: str,
) -> dict[str, str]:
    """
    Summary:
        Return the qualitative Table 32 control intent for daytime occupied-awake conditions.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.5.3
        Annex: none
        Equation/Table: Table 32
        Audit ID: ISO52016-3-TBL-032
        Normative status: normative

    Mathematical form:
        Map HC-MODE, TINT-MODE, RAD-MODE, GLARE-MODE and DAYL-MODE to Lightest, Darkest or Dark(est).

    Parameters:
        hc_mode:
            Type: str
            Unit: dimensionless
            Meaning: Heating, neutral or cooling mode identifier.
            Valid range: HE, NE or CO.
            Source: Table 22 / Table 25 / control-state input
        tint_mode:
            Type: str
            Unit: dimensionless
            Meaning: Operating-temperature mode identifier.
            Valid range: TN, TH, TV or TX when not relevant.
            Source: Table 22 / Table 26 / control-state input
        rad_mode:
            Type: str
            Unit: dimensionless
            Meaning: Radiation mode identifier.
            Valid range: RL, RH or RX when not relevant.
            Source: Table 22 / Table 27 / Annex C threshold logic
        glare_mode:
            Type: str
            Unit: dimensionless
            Meaning: Glare mode identifier.
            Valid range: GN, GY or GX when not relevant.
            Source: Table 22 / Table 29 / control-state input
        daylight_mode:
            Type: str
            Unit: dimensionless
            Meaning: Daylight mode identifier.
            Valid range: LN, LL or LX when not relevant.
            Source: Table 30 / Annex C state identifiers

    Returns:
        Type: dict[str, str]
        Unit: dimensionless
        Meaning: Qualitative state and the associated manual/automated user-behaviour note from Table 32.

    Assumptions:
        - The Table 32 daytime occupied-awake context is already satisfied by the caller.
        - NE is handled with the same qualitative logic as non-heating solar-control cases in Annex C.

    Sign convention:
        - Darker states correspond to larger or more closed/covered solar-control action.

    Unit convention:
        - All inputs and outputs are symbolic dimensionless mode identifiers.

    Applicability:
        - Applicable to ISO 52016-3 reference-control scenarios for active solar shading and chromogenic glazing during daytime and occupied-awake periods.

    Limitations:
        - Table 32 is qualitative; Annex C Tables C.2 to C.5 provide the numerical fraction and state-extension number.

    Raises:
        ValueError: If a required mode identifier is unsupported.

    Examples:
        >>> qualitative_state_from_table_32('CO', 'TV', 'RH', 'GX', 'LL')['qualitative_state']
        'dark_or_darkest'

    Tests:
        Unit tests:
            - tests/test_reference_control_state_logic.py::test_qualitative_state_from_table_32
        Validation cases:
            - none_in_v0_5

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    hc = hc_mode.strip().upper()
    tint = tint_mode.strip().upper()
    rad = rad_mode.strip().upper()
    glare = glare_mode.strip().upper()
    dayl = daylight_mode.strip().upper()
    if hc not in {"HE", "NE", "CO"}:
        raise ValueError("hc_mode must be HE, NE or CO")
    if hc == "HE":
        if glare == "GY":
            state = "darkest"
            manual = "fraction_keeps_light"
        else:
            state = "lightest"
            manual = "fraction_keeps_dark"
        return {
            "qualitative_state": state,
            "manual_user_behaviour": manual,
            "automated_user_behaviour": "not_specified_for_heating_mode_in_table_32",
        }
    if tint not in {"TN", "TH", "TV", "TX"}:
        raise ValueError("tint_mode must be TN, TH, TV or TX")
    if tint == "TN":
        if glare == "GY" and dayl == "LL":
            return {
                "qualitative_state": "dark_or_darkest",
                "manual_user_behaviour": "fraction_keeps_light",
                "automated_user_behaviour": "fraction_intervenes_to_get_more_daylight",
            }
        if glare == "GY":
            return {
                "qualitative_state": "darkest",
                "manual_user_behaviour": "fraction_keeps_light",
                "automated_user_behaviour": "not_specified_for_non_low_daylight_in_table_32",
            }
        return {
            "qualitative_state": "lightest",
            "manual_user_behaviour": "fraction_keeps_dark",
            "automated_user_behaviour": "not_specified_for_no_glare_in_table_32",
        }
    if tint in {"TH", "TV"}:
        if rad == "RL":
            return {
                "qualitative_state": "lightest",
                "manual_user_behaviour": "fraction_keeps_dark",
                "automated_user_behaviour": "not_specified_for_low_radiation_in_table_32",
            }
        if rad != "RH":
            raise ValueError("rad_mode must be RL or RH for TH/TV qualitative state selection")
        if dayl == "LL":
            return {
                "qualitative_state": "dark_or_darkest",
                "manual_user_behaviour": "fraction_keeps_light",
                "automated_user_behaviour": "fraction_intervenes_to_get_more_daylight",
            }
        return {
            "qualitative_state": "darkest",
            "manual_user_behaviour": "fraction_keeps_light",
            "automated_user_behaviour": "not_specified_for_non_low_daylight_in_table_32",
        }
    return {
        "qualitative_state": "lightest",
        "manual_user_behaviour": "fraction_keeps_dark",
        "automated_user_behaviour": "not_specified_for_tx_in_table_32",
    }


def state_identifier_matches_modes(
    state_identifier: str,
    day_mode: str,
    hc_mode: str,
    tint_mode: str,
    rad_mode: str,
    glare_mode: str,
    daylight_mode: str,
) -> bool:
    """
    Summary:
        Test whether an Annex C state identifier matches a concrete set of control modes.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.7.1 and Annex C
        Annex: C
        Equation/Table: Figure 2 and Tables C.2 to C.5
        Audit ID: ISO52016-3-ANNEX-C-STATE-MATCH
        Normative status: normative

    Mathematical form:
        Match each token in DAY-HC-TINT-RAD-GLARE-DAYL, interpreting X as a wildcard and Tx as TN-or-TH.

    Parameters:
        state_identifier:
            Type: str
            Unit: dimensionless
            Meaning: Annex C state identifier such as DA-CO-TV-RH-GX-LL.
            Valid range: Six hyphen-separated Annex C state tokens.
            Source: Annex C Tables C.2 to C.5
        day_mode:
            Type: str
            Unit: dimensionless
            Meaning: DAY-MODE identifier.
            Valid range: DA or NI.
            Source: Table 22 / Table 24 / input control state
        hc_mode:
            Type: str
            Unit: dimensionless
            Meaning: HC-MODE identifier.
            Valid range: HE, NE or CO.
            Source: Table 22 / Table 25 / input control state
        tint_mode:
            Type: str
            Unit: dimensionless
            Meaning: TINT-MODE identifier.
            Valid range: TN, TH or TV.
            Source: Table 22 / Table 26 / input control state
        rad_mode:
            Type: str
            Unit: dimensionless
            Meaning: RAD-MODE identifier.
            Valid range: RL or RH.
            Source: Table 22 / Table 27 / input control state
        glare_mode:
            Type: str
            Unit: dimensionless
            Meaning: GLARE-MODE identifier.
            Valid range: GN or GY.
            Source: Table 22 / Table 29 / input control state
        daylight_mode:
            Type: str
            Unit: dimensionless
            Meaning: DAYL-MODE identifier.
            Valid range: LN or LL.
            Source: Table 30 / input control state

    Returns:
        Type: bool
        Unit: dimensionless
        Meaning: True when the Annex C pattern covers the supplied mode combination.

    Assumptions:
        - Uppercase X in a state token is a wildcard for that token family.
        - The printed Tx token in night states is interpreted as TN or TH, with TV handled by separate rows.

    Sign convention:
        - Not applicable; this is symbolic matching.

    Unit convention:
        - All arguments are symbolic dimensionless identifiers.

    Applicability:
        - Applicable to Annex C Tables C.2 to C.5 state selection.

    Limitations:
        - This function does not validate whether the supplied mode combination is physically reachable.

    Raises:
        ValueError: If state_identifier is not a six-token Annex C identifier.

    Examples:
        >>> state_identifier_matches_modes('DA-CO-TV-RH-GX-LL', 'DA', 'CO', 'TV', 'RH', 'GY', 'LL')
        True
        >>> state_identifier_matches_modes('NI-NE-Tx-RX-GX-LX', 'NI', 'NE', 'TV', 'RL', 'GN', 'LN')
        False

    Tests:
        Unit tests:
            - tests/test_reference_control_state_logic.py::test_state_identifier_matches_modes_with_wildcards
        Validation cases:
            - none_in_v0_5

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    tokens = state_identifier.strip().split("-")
    if len(tokens) != 6:
        raise ValueError("state_identifier must contain six hyphen-separated tokens")
    values = [day_mode, hc_mode, tint_mode, rad_mode, glare_mode, daylight_mode]
    return all(_token_matches(pattern, value) for pattern, value in zip(tokens, values))


def lookup_reference_control_state(
    element_family: str,
    space_category: str,
    control_mode: str,
    day_mode: str,
    hc_mode: str,
    tint_mode: str,
    rad_mode: str,
    glare_mode: str,
    daylight_mode: str,
    occupancy_mode: str = "OCC-AW",
    previous_state_number: int | None = None,
    apply_occupant_correction: bool = True,
    project_root: str | Path | None = None,
) -> dict[str, object]:
    """
    Summary:
        Select the Annex C reference-control state row for a concrete hourly control-mode combination.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.5.3, 6.8.6 and 6.8.7.2
        Annex: C
        Equation/Table: Table 32 and Tables C.2 to C.5
        Audit ID: ISO52016-3-PROC-013
        Normative status: normative

    Mathematical form:
        Resolve Annex C table, match state identifier pattern, then apply Approach 1 correction to the tabulated fraction.

    Parameters:
        element_family:
            Type: str
            Unit: dimensionless
            Meaning: Annex C adaptive element family.
            Valid range: external_or_integrated_roller_or_chromogenic or external_or_integrated_venetian.
            Source: Annex C table headings / input schema
        space_category:
            Type: str
            Unit: dimensionless
            Meaning: Annex C space category.
            Valid range: residential or office.
            Source: Annex C table headings / input schema
        control_mode:
            Type: str
            Unit: dimensionless
            Meaning: Annex C control column group.
            Valid range: manual or automated.
            Source: Annex C Tables C.2 to C.5
        day_mode:
            Type: str
            Unit: dimensionless
            Meaning: DAY-MODE identifier.
            Valid range: DA or NI.
            Source: Table 22 / Table 24 / caller
        hc_mode:
            Type: str
            Unit: dimensionless
            Meaning: HC-MODE identifier.
            Valid range: HE, NE or CO.
            Source: Table 22 / Table 25 / caller
        tint_mode:
            Type: str
            Unit: dimensionless
            Meaning: TINT-MODE identifier.
            Valid range: TN, TH or TV.
            Source: Table 22 / Table 26 / caller
        rad_mode:
            Type: str
            Unit: dimensionless
            Meaning: RAD-MODE identifier.
            Valid range: RL or RH.
            Source: Table 22 / Table 27 / caller
        glare_mode:
            Type: str
            Unit: dimensionless
            Meaning: GLARE-MODE identifier.
            Valid range: GN or GY.
            Source: Table 22 / Table 29 / caller
        daylight_mode:
            Type: str
            Unit: dimensionless
            Meaning: DAYL-MODE identifier used in Annex C state labels.
            Valid range: LN or LL.
            Source: Table 30 / caller
        occupancy_mode:
            Type: str
            Unit: dimensionless
            Meaning: Occupancy mode for applying Annex C occupied/unoccupied comments.
            Valid range: OCC-AW, OCC-SLP or UNOCC.
            Source: Table 22 / input schedule
        previous_state_number:
            Type: int | None
            Unit: dimensionless
            Meaning: Previous occupied state used for manual unoccupied or sleeping handling.
            Valid range: 1 to 23 or None.
            Source: previous hourly state history
        apply_occupant_correction:
            Type: bool
            Unit: dimensionless
            Meaning: Whether the Annex C correction column is applied when allowed by the occupancy/control rule.
            Valid range: True or False.
            Source: control scenario option
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Root folder containing the package data directory.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: dict[str, object]
        Unit: dimensionless
        Meaning: Selected table number, state row, qualitative Table 32 intent and corrected extension fraction.

    Assumptions:
        - Input modes have already been identified by the applicable Table 24 to Table 30 methods.
        - Manual unoccupied or sleeping periods use previous_state_number, consistent with Annex C comments.
        - Automated residential unoccupied or sleeping periods are treated as occupied but without occupant correction.
        - Automated office unoccupied periods suppress glare and low-daylight occupant correction as stated in Annex C comments.

    Sign convention:
        - Positive correction increases extension/darkening; negative correction decreases it.

    Unit convention:
        - Fractions are dimensionless and are not clamped.
        - All mode arguments are symbolic dimensionless identifiers.

    Applicability:
        - Applicable to the first v0.5 state-selection layer for active solar shading and chromogenic glazing reference scenarios.

    Limitations:
        - Does not calculate DAY-MODE, HC-MODE, TINT-MODE, RAD-MODE, GLARE-MODE or DAYL-MODE from hourly physics by itself.
        - Does not execute a full ISO 52016-1 hourly thermal-zone balance.
        - Does not model internal roller blinds or actively ventilated cavity rules.

    Raises:
        ValueError: If occupancy/control arguments are invalid or manual unoccupied handling lacks previous_state_number.
        KeyError: If no unique Annex C state row matches the mode combination.

    Examples:
        >>> lookup_reference_control_state('external_or_integrated_venetian', 'office', 'automated', 'NI', 'HE', 'TN', 'RL', 'GN', 'LN')['state_number']
        19

    Tests:
        Unit tests:
            - tests/test_reference_control_state_logic.py::test_lookup_reference_control_state_daytime_occupied_awake
            - tests/test_reference_control_state_logic.py::test_lookup_reference_control_state_manual_unoccupied_requires_previous_state
            - tests/test_reference_control_state_logic.py::test_lookup_reference_control_state_automated_residential_without_correction
        Validation cases:
            - none_in_v0_5

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    control = control_mode.strip().lower()
    if control not in {"manual", "automated"}:
        raise ValueError("control_mode must be 'manual' or 'automated'")
    occupancy = occupancy_mode.strip().upper()
    if occupancy not in {"OCC-AW", "OCC-SLP", "UNOCC"}:
        raise ValueError("occupancy_mode must be OCC-AW, OCC-SLP or UNOCC")
    table_number = resolve_annex_c_state_table(element_family, space_category, project_root)
    selection_rule = "occupied_awake_direct_state_match"
    correction_allowed = bool(apply_occupant_correction)
    day = day_mode.strip().upper()
    hc = hc_mode.strip().upper()
    tint = tint_mode.strip().upper()
    rad = rad_mode.strip().upper()
    glare = glare_mode.strip().upper()
    dayl = daylight_mode.strip().upper()

    if control == "manual" and occupancy in {"OCC-SLP", "UNOCC"}:
        if previous_state_number is None:
            raise ValueError("previous_state_number is required for manual OCC-SLP or UNOCC state persistence")
        row = get_annex_c_state_position(table_number, control, int(previous_state_number), project_root)
        selection_rule = "manual_same_position_as_last_occupied_hour"
    else:
        if control == "automated" and occupancy in {"OCC-SLP", "UNOCC"} and space_category.strip() == "office":
            glare = "GN"
            if dayl == "LL":
                dayl = "LN"
            correction_allowed = False
            selection_rule = "automated_office_unoccupied_no_glare_no_low_daylight_no_correction"
        elif control == "automated" and occupancy in {"OCC-SLP", "UNOCC"}:
            correction_allowed = False
            selection_rule = "automated_residential_same_as_occupied_without_occupant_correction"
        matches = []
        root = Path(project_root) if project_root is not None else Path(__file__).resolve().parents[1]
        from .annex_c import list_annex_c_state_positions
        for candidate in list_annex_c_state_positions(root):
            if candidate["table_number"] != table_number or candidate["control_mode"] != control:
                continue
            if state_identifier_matches_modes(candidate["state_identifier"], day, hc, tint, rad, glare, dayl):
                matches.append(candidate)
        if len(matches) != 1:
            raise KeyError(f"Expected one Annex C state match, got {len(matches)} for table={table_number}, modes={(day, hc, tint, rad, glare, dayl)}")
        row = matches[0]

    qualitative = qualitative_state_from_table_32(hc, tint, rad, glare, dayl) if day == "DA" and occupancy == "OCC-AW" else {
        "qualitative_state": "outside_table_32_daytime_occupied_awake_scope",
        "manual_user_behaviour": "see_annex_c_table_comment",
        "automated_user_behaviour": "see_annex_c_table_comment",
    }
    fraction_by_rule = float(row["fraction_extended_by_rule"])
    correction = float(row["occupant_correction_fraction"])
    corrected = apply_user_behaviour_approach_1(fraction_by_rule, correction, correction_allowed)
    return {
        "table_number": table_number,
        "state_number": int(row["state_number"]),
        "state_identifier": row["state_identifier"],
        "control_mode": control,
        "occupancy_mode": occupancy,
        "selection_rule": selection_rule,
        "modes_used": {
            "day_mode": day,
            "hc_mode": hc,
            "tint_mode": tint,
            "rad_mode": rad,
            "glare_mode": glare,
            "daylight_mode": dayl,
        },
        "qualitative_table_32": qualitative,
        "fraction_extended_by_rule": fraction_by_rule,
        "occupant_correction_fraction": correction,
        "occupant_correction_applied": correction_allowed,
        "corrected_extended_fraction": corrected,
        "state_extension_number_for_extended_part": int(row["state_extension_number_for_extended_part"]),
        "source_row": row,
    }


def _token_matches(pattern: str, value: str) -> bool:
    pat = pattern.strip()
    val = value.strip().upper()
    if pat == "Tx":
        return val in {"TN", "TH"}
    up = pat.upper()
    if len(up) == 2 and up[1] == "X":
        return val.startswith(up[0])
    return up == val
