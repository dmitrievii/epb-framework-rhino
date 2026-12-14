"""Hourly time-aggregation helpers for ISO 52016-3 Clause 6.2."""

from __future__ import annotations

from collections import defaultdict
from datetime import datetime, timedelta
from typing import Sequence


def _parse_timestamp(timestamp_iso: str) -> datetime:
    if not isinstance(timestamp_iso, str) or not timestamp_iso.strip():
        raise ValueError("timestamp entries must be non-empty ISO datetime strings")
    return datetime.fromisoformat(timestamp_iso.replace("Z", "+00:00"))


def _period_key(timestamp: datetime, aggregation_period: str) -> str:
    if aggregation_period == "daily":
        return timestamp.strftime("%Y-%m-%d")
    if aggregation_period == "monthly":
        return timestamp.strftime("%Y-%m")
    if aggregation_period == "annual":
        return timestamp.strftime("%Y")
    raise ValueError("aggregation_period must be 'daily', 'monthly', or 'annual'")


def validate_hourly_time_step(time_step_h: float) -> bool:
    """
    Summary:
        Validate that the calculation time interval is exactly hourly.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.2
        Annex: none
        Equation/Table: unnumbered calculation time interval requirement
        Audit ID: ISO52016-3-PROC-001
        Normative status: normative

    Mathematical form:
        Accept only Δt = 1 h for the ISO 52016-3 calculation time interval.

    Parameters:
        time_step_h:
            Type: float
            Unit: h
            Meaning: Calculation time interval.
            Valid range: Exactly 1.0 h within numerical tolerance.
            Source: input/schema

    Returns:
        Type: bool
        Unit: dimensionless
        Meaning: True if the time step is the ISO 52016-3 hourly interval.

    Assumptions:
        - The package uses hours as the public time-step unit.
        - Shorter intervals are not enabled in this audited package version.

    Sign convention:
        - Time intervals shall be positive.

    Unit convention:
        - The input is expressed in hours, not seconds.

    Applicability:
        - Valid for package input validation and hourly post-processing scaffolding.

    Limitations:
        - Does not validate timestamp continuity; use validate_hourly_timestamp_sequence for that.

    Raises:
        ValueError: If time_step_h is not exactly 1 h.

    Examples:
        >>> validate_hourly_time_step(1.0)
        True

    Tests:
        Unit tests:
            - tests/test_time_aggregation_and_classification.py::test_validate_hourly_time_step_accepts_one_hour
            - tests/test_time_aggregation_and_classification.py::test_validate_hourly_time_step_rejects_half_hour
        Validation cases:
            - none_in_v0_13

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if abs(float(time_step_h) - 1.0) > 1e-12:
        raise ValueError("ISO 52016-3 Clause 6.2 requires an hourly calculation time interval: time_step_h must equal 1.0")
    return True


def validate_hourly_timestamp_sequence(timestamps_iso: Sequence[str], time_step_h: float = 1.0) -> bool:
    """
    Summary:
        Validate that a timestamp sequence advances by a constant hourly interval.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.2
        Annex: none
        Equation/Table: unnumbered calculation time interval requirement
        Audit ID: ISO52016-3-PROC-001
        Normative status: normative

    Mathematical form:
        For every consecutive pair, require t[i] - t[i-1] = Δt and Δt = 1 h.

    Parameters:
        timestamps_iso:
            Type: Sequence[str]
            Unit: ISO datetime
            Meaning: Ordered timestamps for hourly calculation records.
            Valid range: Non-empty monotonically increasing sequence with one-hour spacing.
            Source: input/time-series driver
        time_step_h:
            Type: float
            Unit: h
            Meaning: Expected time interval between consecutive timestamps.
            Valid range: Exactly 1 h in this package version.
            Source: input/schema/default

    Returns:
        Type: bool
        Unit: dimensionless
        Meaning: True if all consecutive timestamps are one hour apart.

    Assumptions:
        - Timestamps are provided in chronological order.
        - ISO 8601 strings with or without timezone offsets are accepted if Python can parse them.

    Sign convention:
        - Time shall increase forward; zero or negative time increments are rejected.

    Unit convention:
        - The expected interval is expressed in hours and internally compared as a timedelta.

    Applicability:
        - Valid for checking hourly input series before daily, monthly, or annual aggregation.

    Limitations:
        - Does not infer missing timestamps or fill gaps.

    Raises:
        ValueError: If the sequence is empty, unparseable, non-hourly, or has gaps.

    Examples:
        >>> validate_hourly_timestamp_sequence(['2023-01-01T00:00:00', '2023-01-01T01:00:00'])
        True

    Tests:
        Unit tests:
            - tests/test_time_aggregation_and_classification.py::test_validate_hourly_timestamp_sequence_detects_gap
        Validation cases:
            - none_in_v0_13

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    validate_hourly_time_step(time_step_h)
    if not timestamps_iso:
        raise ValueError("timestamps_iso must contain at least one timestamp")
    parsed = [_parse_timestamp(item) for item in timestamps_iso]
    expected_delta = timedelta(hours=float(time_step_h))
    for index in range(1, len(parsed)):
        actual_delta = parsed[index] - parsed[index - 1]
        if abs(actual_delta.total_seconds() - expected_delta.total_seconds()) > 1e-9:
            raise ValueError(f"timestamps_iso is not hourly at index {index}: delta is {actual_delta}")
    return True


def aggregate_hourly_outputs(
    timestamps_iso: Sequence[str],
    values: Sequence[float],
    aggregation_period: str,
    aggregation_method: str,
    *,
    require_complete_hourly_sequence: bool = True,
    allow_negative_values: bool = True,
) -> dict[str, float]:
    """
    Summary:
        Aggregate hourly output values to daily, monthly, or annual totals or means.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.2
        Annex: none
        Equation/Table: unnumbered daily/monthly/yearly aggregation procedure
        Audit ID: ISO52016-3-PROC-001
        Normative status: normative

    Mathematical form:
        For each period p, compute either Σ x_h over h ∈ p or mean(x_h) over h ∈ p.

    Parameters:
        timestamps_iso:
            Type: Sequence[str]
            Unit: ISO datetime
            Meaning: Hourly timestamps corresponding to the values.
            Valid range: Same length as values; one-hour spacing when require_complete_hourly_sequence is true.
            Source: hourly calculation output
        values:
            Type: Sequence[float]
            Unit: variable-specific
            Meaning: Hourly values to be aggregated.
            Valid range: Numeric values; negative values allowed only if allow_negative_values is true.
            Source: ISO 52016-1/ISO 52016-3 hourly output series
        aggregation_period:
            Type: str
            Unit: dimensionless
            Meaning: Target aggregation period.
            Valid range: daily, monthly, or annual.
            Source: caller
        aggregation_method:
            Type: str
            Unit: dimensionless
            Meaning: Aggregation operator.
            Valid range: total or mean.
            Source: caller
        require_complete_hourly_sequence:
            Type: bool
            Unit: dimensionless
            Meaning: Whether to reject timestamp gaps.
            Valid range: true or false.
            Source: caller/default
        allow_negative_values:
            Type: bool
            Unit: dimensionless
            Meaning: Whether signed hourly quantities are accepted.
            Valid range: true or false.
            Source: caller/default

    Returns:
        Type: dict[str, float]
        Unit: same as input for mean; accumulated input-unit per hour-index for total
        Meaning: Mapping from period identifier to aggregated value.

    Assumptions:
        - Values are already hourly calculation outputs.
        - The function does not infer whether a series represents power, energy, temperature, or a property.

    Sign convention:
        - Signed heat-flow-like quantities may be aggregated if allow_negative_values is true.
        - Negative values are rejected when allow_negative_values is false.

    Unit convention:
        - No silent unit conversion is performed.
        - For W to kWh conversion, the caller shall explicitly prepare hourly energy values before aggregation.

    Applicability:
        - Valid for ISO 52016-3 post-processing support where daily, monthly, or annual values are derived from hourly data.

    Limitations:
        - Does not classify whether total or mean is appropriate for a physical variable.
        - Does not complete missing calendar periods.

    Raises:
        ValueError: If input lengths differ, timestamps are invalid, aggregation options are unsupported, or forbidden negative values occur.

    Examples:
        >>> aggregate_hourly_outputs(['2023-01-01T00:00:00','2023-01-01T01:00:00'], [1.0, 3.0], 'daily', 'mean')
        {'2023-01-01': 2.0}

    Tests:
        Unit tests:
            - tests/test_time_aggregation_and_classification.py::test_aggregate_hourly_outputs_monthly_total
            - tests/test_time_aggregation_and_classification.py::test_aggregate_hourly_outputs_signed_mean_allowed
        Validation cases:
            - none_in_v0_13

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if len(timestamps_iso) != len(values):
        raise ValueError("timestamps_iso and values must have the same length")
    if not values:
        raise ValueError("values must contain at least one hourly value")
    if aggregation_method not in {"total", "mean"}:
        raise ValueError("aggregation_method must be 'total' or 'mean'")
    if not allow_negative_values and any(float(value) < 0.0 for value in values):
        raise ValueError("negative values are not allowed for this aggregation")
    if require_complete_hourly_sequence:
        validate_hourly_timestamp_sequence(timestamps_iso)
    parsed = [_parse_timestamp(item) for item in timestamps_iso]
    grouped: dict[str, list[float]] = defaultdict(list)
    for timestamp, value in zip(parsed, values):
        grouped[_period_key(timestamp, aggregation_period)].append(float(value))
    result: dict[str, float] = {}
    for key in sorted(grouped):
        period_values = grouped[key]
        if aggregation_method == "total":
            result[key] = sum(period_values)
        else:
            result[key] = sum(period_values) / len(period_values)
    return result


def count_hours_by_period(
    timestamps_iso: Sequence[str],
    aggregation_period: str,
    *,
    require_complete_hourly_sequence: bool = True,
) -> dict[str, int]:
    """
    Summary:
        Count hourly records per daily, monthly, or annual aggregation period.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.2
        Annex: none
        Equation/Table: unnumbered aggregation of number of hours per month
        Audit ID: ISO52016-3-PROC-001
        Normative status: normative

    Mathematical form:
        For each period p, compute N_p = count(h ∈ p).

    Parameters:
        timestamps_iso:
            Type: Sequence[str]
            Unit: ISO datetime
            Meaning: Hourly timestamps whose records are counted.
            Valid range: Non-empty ISO datetime strings; one-hour spacing when required.
            Source: hourly calculation output
        aggregation_period:
            Type: str
            Unit: dimensionless
            Meaning: Target period for the count.
            Valid range: daily, monthly, or annual.
            Source: caller
        require_complete_hourly_sequence:
            Type: bool
            Unit: dimensionless
            Meaning: Whether to reject non-hourly gaps before counting.
            Valid range: true or false.
            Source: caller/default

    Returns:
        Type: dict[str, int]
        Unit: h-count
        Meaning: Number of hourly records per requested period.

    Assumptions:
        - Each timestamp represents one hourly calculation interval.
        - The timestamps are the authoritative record count.

    Sign convention:
        - Counts are non-negative.

    Unit convention:
        - The returned count is the number of hourly intervals, not seconds.

    Applicability:
        - Valid for reporting the number of hours used in monthly or annual post-processing.

    Limitations:
        - Does not infer missing hours if require_complete_hourly_sequence is false.

    Raises:
        ValueError: If timestamps are missing, unparseable, non-hourly, or the aggregation period is unsupported.

    Examples:
        >>> count_hours_by_period(['2023-01-01T00:00:00', '2023-01-01T01:00:00'], 'monthly')
        {'2023-01': 2}

    Tests:
        Unit tests:
            - tests/test_time_aggregation_and_classification.py::test_count_hours_by_period_monthly
        Validation cases:
            - none_in_v0_13

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if require_complete_hourly_sequence:
        validate_hourly_timestamp_sequence(timestamps_iso)
    if not timestamps_iso:
        raise ValueError("timestamps_iso must contain at least one timestamp")
    counts: dict[str, int] = defaultdict(int)
    for item in timestamps_iso:
        counts[_period_key(_parse_timestamp(item), aggregation_period)] += 1
    return dict(sorted(counts.items()))
