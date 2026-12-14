"""User-behaviour adjustment helpers for ISO 52016-3 reference control scenarios."""

from __future__ import annotations


def apply_user_behaviour_approach_1(
    fraction_extended_by_rule: float,
    occupant_correction_fraction: float,
    apply_correction: bool = True,
) -> float:
    """
    Summary:
        Apply the default area-fraction translation for deviating occupants or occupant intervention.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.6.2
        Annex: C
        Equation/Table: Tables C.2 to C.5 correction columns
        Audit ID: ISO52016-3-PROC-012
        Normative status: normative

    Mathematical form:
        fraction_out = fraction_by_rule + correction if apply_correction else fraction_by_rule.

    Parameters:
        fraction_extended_by_rule:
            Type: float
            Unit: dimensionless fraction
            Meaning: By-rule fraction of the adaptive element in the extended or darkened state.
            Valid range: Values printed in Annex C; not forcibly clamped to 0 to 1.
            Source: Annex C Tables C.2 to C.5
        occupant_correction_fraction:
            Type: float
            Unit: dimensionless fraction
            Meaning: Manual non-response or automated occupant-intervention correction fraction.
            Valid range: Values printed in Annex C; can be negative.
            Source: Annex C Tables C.2 to C.5
        apply_correction:
            Type: bool
            Unit: dimensionless
            Meaning: Whether the Annex C correction column is applied.
            Valid range: True or False.
            Source: control scenario and occupancy handling

    Returns:
        Type: float
        Unit: dimensionless fraction
        Meaning: Corrected extension fraction after Approach 1 treatment.

    Assumptions:
        - Approach 1 from Clause 6.8.6.2 is selected.
        - Annex C correction values are statistical fractions and are not clamped by this function.

    Sign convention:
        - Positive correction increases the extended/darkened fraction.
        - Negative correction decreases the extended/darkened fraction.

    Unit convention:
        - All inputs and output are dimensionless fractions.

    Applicability:
        - Applicable to the v0.5 Annex C reference-control state-selection scaffolding.

    Limitations:
        - Approach 2 and Approach 3 from Clause 6.8.6 are not implemented.

    Raises:
        TypeError: If a numeric input cannot be converted to float.

    Examples:
        >>> apply_user_behaviour_approach_1(1.0, -0.2)
        0.8
        >>> apply_user_behaviour_approach_1(1.0, -0.2, apply_correction=False)
        1.0

    Tests:
        Unit tests:
            - tests/test_reference_control_state_logic.py::test_apply_user_behaviour_approach_1
        Validation cases:
            - none_in_v0_5

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    base = float(fraction_extended_by_rule)
    if not apply_correction:
        return base
    return base + float(occupant_correction_fraction)
