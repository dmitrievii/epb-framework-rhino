"""Hourly time-history control engine for ISO 52016-3 reference scenarios."""

from __future__ import annotations

from pathlib import Path
from statistics import mean
from typing import Any

from .reference_scenarios import lookup_reference_control_state


def run_reference_control_time_history(
    element_family: str,
    space_category: str,
    control_mode: str,
    hourly_control_modes: list[dict[str, str]],
    initial_previous_state_number: int | None = None,
    apply_occupant_correction: bool = True,
    project_root: str | Path | None = None,
) -> list[dict[str, Any]]:
    """
    Summary:
        Execute Annex C reference-control state selection across an hourly control-mode sequence.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.5.2, 6.8.6 and 6.8.7.2
        Annex: C
        Equation/Table: Tables C.2 to C.5 comments and Table 32
        Audit ID: ISO52016-3-PROC-018
        Normative status: normative

    Mathematical form:
        For each hourly record, select the Annex C state. For manual OCC-SLP or UNOCC records, pass the immediately previous selected state as the persisted state. For automated residential and office records, delegate the unoccupied/sleeping rules to lookup_reference_control_state.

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
            Meaning: Control column group for Annex C state-position tables.
            Valid range: manual or automated.
            Source: Annex C Tables C.2 to C.5
        hourly_control_modes:
            Type: list[dict[str, str]]
            Unit: one record per hour
            Meaning: Sequence of hourly DAY, HC, TINT, RAD, GLARE, DAYL and OCC mode identifiers.
            Valid range: Non-empty list with one-hour records accepted by lookup_reference_control_state.
            Source: Derived mode layer or explicit user input
        initial_previous_state_number:
            Type: int | None
            Unit: dimensionless
            Meaning: Previous selected state before the first record, needed if the first manual record is OCC-SLP or UNOCC.
            Valid range: 1 to 23 or None.
            Source: previous simulation history or explicit initial condition
        apply_occupant_correction:
            Type: bool
            Unit: dimensionless
            Meaning: Whether Annex C occupant correction is allowed when not suppressed by occupancy/control rules.
            Valid range: True or False.
            Source: control scenario option
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Package root containing the Annex C data files.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: list[dict[str, Any]]
        Unit: dimensionless hourly records
        Meaning: Hourly selected states, persisted previous-state metadata, correction status and Annex C source rows.

    Assumptions:
        - Each record represents exactly one calculation time interval of 1 h.
        - The input sequence already contains mode identifiers from Table 24 to Table 30 methods or equivalent external derivation.
        - Manual unoccupied or sleeping records keep the immediately previous selected state.
        - Automated residential and office unoccupied/sleeping handling follows the rule already implemented in lookup_reference_control_state.

    Sign convention:
        - Positive occupant correction increases extension/darkening; negative correction decreases it.

    Unit convention:
        - State numbers and symbolic modes are dimensionless.
        - The time basis is hourly; this function performs no interpolation or unit conversion.

    Applicability:
        - Applicable to ISO 52016-3 Annex C active solar shading and chromogenic-glazing reference scenarios represented by Tables C.2 to C.5.

    Limitations:
        - This is a reference-control state engine, not a full ISO 52016-1 hourly thermal-zone calculation.
        - It does not derive mode identifiers from weather, indoor temperatures, solar position, glare or daylight calculations.
        - It does not implement actively ventilated cavity Table 34 rules.

    Raises:
        ValueError: If the sequence is empty, a manual first unoccupied/sleeping record has no previous state, or a control record is invalid.
        KeyError: If no unique Annex C state row matches a supplied mode combination.

    Examples:
        >>> seq = [{'day_mode': 'DA', 'hc_mode': 'CO', 'tint_mode': 'TV', 'rad_mode': 'RH', 'glare_mode': 'GN', 'daylight_mode': 'LN', 'occupancy_mode': 'OCC-AW'}]
        >>> run_reference_control_time_history('external_or_integrated_roller_or_chromogenic', 'residential', 'manual', seq)[0]['state_number']
        17

    Tests:
        Unit tests:
            - tests/test_time_history_control_engine.py::test_manual_unoccupied_and_sleeping_persist_previous_state
            - tests/test_time_history_control_engine.py::test_automated_residential_unoccupied_uses_same_state_without_correction
            - tests/test_time_history_control_engine.py::test_automated_office_unoccupied_suppresses_glare_daylight_correction
        Validation cases:
            - none_in_v0_7

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not hourly_control_modes:
        raise ValueError("hourly_control_modes must contain at least one hourly record")
    control = control_mode.strip().lower()
    previous_state_number = initial_previous_state_number
    results: list[dict[str, Any]] = []
    for hour_index, record in enumerate(hourly_control_modes):
        occupancy_mode = str(record.get("occupancy_mode", "OCC-AW")).upper()
        previous_state_number_used = previous_state_number if control == "manual" and occupancy_mode in {"OCC-SLP", "UNOCC"} else None
        if control == "manual" and occupancy_mode in {"OCC-SLP", "UNOCC"} and previous_state_number_used is None:
            raise ValueError(
                f"hourly_control_modes[{hour_index}] requires a previous state for manual {occupancy_mode}; "
                "provide initial_previous_state_number or start with an occupied-awake record"
            )
        selected = lookup_reference_control_state(
            element_family=element_family,
            space_category=space_category,
            control_mode=control,
            day_mode=str(record["day_mode"]),
            hc_mode=str(record["hc_mode"]),
            tint_mode=str(record["tint_mode"]),
            rad_mode=str(record["rad_mode"]),
            glare_mode=str(record["glare_mode"]),
            daylight_mode=str(record["daylight_mode"]),
            occupancy_mode=occupancy_mode,
            previous_state_number=previous_state_number_used,
            apply_occupant_correction=apply_occupant_correction,
            project_root=project_root,
        )
        previous_state_number = int(selected["state_number"])
        results.append({
            "hour_index": hour_index,
            "input_modes": {
                "day_mode": str(record["day_mode"]).upper(),
                "hc_mode": str(record["hc_mode"]).upper(),
                "tint_mode": str(record["tint_mode"]).upper(),
                "rad_mode": str(record["rad_mode"]).upper(),
                "glare_mode": str(record["glare_mode"]).upper(),
                "daylight_mode": str(record["daylight_mode"]).upper(),
                "occupancy_mode": occupancy_mode,
            },
            "previous_state_number_used": previous_state_number_used,
            "state_persisted_from_previous_hour": previous_state_number_used is not None,
            "selection": selected,
            "state_number": selected["state_number"],
            "state_identifier": selected["state_identifier"],
            "corrected_extended_fraction": selected["corrected_extended_fraction"],
            "state_extension_number_for_extended_part": selected["state_extension_number_for_extended_part"],
            "selection_rule": selected["selection_rule"],
        })
    return results


def summarize_reference_control_time_history(hourly_results: list[dict[str, Any]]) -> dict[str, Any]:
    """
    Summary:
        Summarize hourly Annex C reference-control state selections.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.10 and 7
        Annex: none
        Equation/Table: post-processing statistics on state use
        Audit ID: ISO52016-3-PROC-019
        Normative status: informative

    Mathematical form:
        Count hourly state-number occurrences, count selection-rule occurrences and average corrected extension fractions.

    Parameters:
        hourly_results:
            Type: list[dict[str, Any]]
            Unit: dimensionless hourly records
            Meaning: Output of run_reference_control_time_history.
            Valid range: Non-empty or empty list of hourly result dictionaries.
            Source: run_reference_control_time_history

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: Summary with total hours, state counts, selection-rule counts and mean corrected extension fraction.

    Assumptions:
        - Each input record has the keys produced by run_reference_control_time_history.
        - Each record represents one hour.

    Sign convention:
        - Positive occupant correction increases extension/darkening; negative correction decreases it in the source hourly records.

    Unit convention:
        - Counts are hours because the time step is 1 h.
        - Fractions are dimensionless.

    Applicability:
        - Applicable as a lightweight quality-control statistic for ISO 52016-3 reference-control state histories.

    Limitations:
        - The summary is not an energy or comfort KPI from ISO 52016-3 Table 6.
        - It does not weight states by area, irradiance or temperature difference.

    Raises:
        KeyError: If an hourly result lacks required keys.
        TypeError: If values cannot be converted to the expected numeric form.

    Examples:
        >>> summarize_reference_control_time_history([])['total_hours']
        0

    Tests:
        Unit tests:
            - tests/test_time_history_control_engine.py::test_state_history_summary_counts_states
        Validation cases:
            - none_in_v0_7

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    state_counts: dict[str, int] = {}
    rule_counts: dict[str, int] = {}
    fractions: list[float] = []
    for row in hourly_results:
        state_key = str(row["state_number"])
        rule_key = str(row["selection_rule"])
        state_counts[state_key] = state_counts.get(state_key, 0) + 1
        rule_counts[rule_key] = rule_counts.get(rule_key, 0) + 1
        fractions.append(float(row["corrected_extended_fraction"]))
    return {
        "total_hours": len(hourly_results),
        "state_number_counts_h": state_counts,
        "selection_rule_counts_h": rule_counts,
        "mean_corrected_extended_fraction": mean(fractions) if fractions else None,
    }
