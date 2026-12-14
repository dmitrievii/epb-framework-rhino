"""Detailed-model convergence helpers for ISO 52016-3 Clause 6.5.2."""

from __future__ import annotations

from collections.abc import Mapping, Sequence
from math import isfinite
from typing import Any


def _coerce_property_mapping(
    property_values_by_id_same_unit: Mapping[str, float] | Sequence[float],
    argument_name: str,
) -> dict[str, float]:
    if isinstance(property_values_by_id_same_unit, Mapping):
        if not property_values_by_id_same_unit:
            raise ValueError(f"{argument_name} must not be empty")
        result = {str(key): float(value) for key, value in property_values_by_id_same_unit.items()}
    elif isinstance(property_values_by_id_same_unit, Sequence) and not isinstance(property_values_by_id_same_unit, (str, bytes, bytearray)):
        if len(property_values_by_id_same_unit) == 0:
            raise ValueError(f"{argument_name} must not be empty")
        result = {f"property_{index + 1}": float(value) for index, value in enumerate(property_values_by_id_same_unit)}
    else:
        raise TypeError(f"{argument_name} must be a mapping or a non-string sequence")
    for key, value in result.items():
        if not key:
            raise ValueError(f"{argument_name} contains an empty property identifier")
        if not isfinite(value):
            raise ValueError(f"{argument_name}[{key!r}] must be finite")
    return result


def check_property_convergence(
    previous_property_values_by_id_same_unit: Mapping[str, float] | Sequence[float],
    current_property_values_by_id_same_unit: Mapping[str, float] | Sequence[float],
    convergence_tolerance_same_unit: float = 0.03,
) -> dict[str, Any]:
    """
    Summary:
        Check whether two successive detailed-model property iterations satisfy the ISO 52016-3 convergence criterion.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.5.2
        Annex: none
        Equation/Table: Unnumbered convergence procedure
        Audit ID: ISO52016-3-PROC-005
        Normative status: normative

    Mathematical form:
        For each property p, compute |p_current - p_previous| and require max(|Δp|) <= 0.03 by default.

    Parameters:
        previous_property_values_by_id_same_unit:
            Type: Mapping[str, float] | Sequence[float]
            Unit: same unit as the corresponding calculated property
            Meaning: Property values from the previous detailed-model iteration.
            Valid range: Non-empty finite numeric mapping or sequence.
            Source: detailed adaptive-envelope model iteration
        current_property_values_by_id_same_unit:
            Type: Mapping[str, float] | Sequence[float]
            Unit: same unit as the corresponding calculated property
            Meaning: Property values from the current detailed-model iteration.
            Valid range: Non-empty finite numeric mapping or sequence with the same identifiers/length as the previous values.
            Source: detailed adaptive-envelope model iteration
        convergence_tolerance_same_unit:
            Type: float
            Unit: same unit as the compared property values
            Meaning: Maximum permitted absolute change between successive iterations.
            Valid range: finite non-negative number; default 0.03 from ISO 52016-3 Clause 6.5.2.
            Source: standard/default or explicit input

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless summary with same-unit differences
        Meaning: Convergence status, maximum absolute change, and per-property differences.

    Assumptions:
        - The standard gives the convergence criterion as 0.03 on calculated properties; this helper applies it as an absolute same-unit iteration change.
        - The detailed ISO 15099 / ISO 52022-3 component-property solver is external to this package.
        - The caller supplies comparable property values using consistent units and property identifiers.

    Sign convention:
        - Signed change is current minus previous.
        - Convergence is based on the absolute value of the signed change.

    Unit convention:
        - No unit conversion is performed.
        - All compared values and the tolerance must use the same unit convention per property.

    Applicability:
        - Applicable as a stopping/checking helper for variable component properties in a detailed adaptive building envelope element model.
        - Applicable only after the caller has calculated the detailed-model property values for two successive iterations.

    Limitations:
        - This function does not perform the iterative detailed-model calculation itself.
        - This function does not determine whether the properties are physically valid for ISO 15099 or ISO 52022-3.
        - Mixed-unit property dictionaries shall not be compared unless the caller has normalized them consistently.

    Raises:
        TypeError: If either property collection is not a mapping or non-string sequence.
        ValueError: If inputs are empty, non-finite, have different property identifiers, or the tolerance is negative/non-finite.

    Examples:
        >>> result = check_property_convergence({'g': 0.35, 'tau_v': 0.42}, {'g': 0.36, 'tau_v': 0.44})
        >>> result['converged']
        True

    Tests:
        Unit tests:
            - tests/test_detailed_model_convergence_check.py::test_check_property_convergence_passes_for_small_changes
            - tests/test_detailed_model_convergence_check.py::test_check_property_convergence_fails_for_large_change
            - tests/test_detailed_model_convergence_check.py::test_check_property_convergence_boundary_equal_tolerance_passes
            - tests/test_detailed_model_convergence_check.py::test_check_property_convergence_preserves_signed_change
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    tolerance = float(convergence_tolerance_same_unit)
    if not isfinite(tolerance) or tolerance < 0:
        raise ValueError("convergence_tolerance_same_unit must be finite and non-negative")

    previous = _coerce_property_mapping(previous_property_values_by_id_same_unit, "previous_property_values_by_id_same_unit")
    current = _coerce_property_mapping(current_property_values_by_id_same_unit, "current_property_values_by_id_same_unit")
    if set(previous) != set(current):
        missing_in_current = sorted(set(previous) - set(current))
        extra_in_current = sorted(set(current) - set(previous))
        raise ValueError(
            "previous and current property identifiers must match; "
            f"missing_in_current={missing_in_current}, extra_in_current={extra_in_current}"
        )

    property_changes: list[dict[str, Any]] = []
    max_absolute_change = 0.0
    for property_id in sorted(previous):
        signed_change = current[property_id] - previous[property_id]
        absolute_change = abs(signed_change)
        max_absolute_change = max(max_absolute_change, absolute_change)
        property_changes.append(
            {
                "property_id": property_id,
                "previous_value_same_unit": previous[property_id],
                "current_value_same_unit": current[property_id],
                "signed_change_same_unit": signed_change,
                "absolute_change_same_unit": absolute_change,
                "converged": absolute_change <= tolerance + 1e-12,
            }
        )

    return {
        "converged": max_absolute_change <= tolerance + 1e-12,
        "convergence_tolerance_same_unit": tolerance,
        "max_absolute_change_same_unit": max_absolute_change,
        "property_count": len(property_changes),
        "property_changes": property_changes,
    }
