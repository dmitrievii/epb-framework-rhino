"""Time-series aggregation and reporting helpers for ISO 52017-1 hourly/subhourly load-control outputs."""

from __future__ import annotations

from dataclasses import dataclass
from math import isfinite
from typing import Any, Sequence

from .hourly_driver import HourlyLoadControlTimeSeriesResult


@dataclass(frozen=True)
class HeatFlowAggregationResult:
    """
    Summary:
        Aggregated energy and peak-load result for a constant-interval sensible heat-flow sequence.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 5.1, 6.1, 6.2, 6.4.7.3 and 7.1
        Table/Equation: Table 2 output data and calculation report requirement
        Audit ID: TB-52017-004; CL-52017-017; CL-52017-018; CL-52017-023; CL-52017-026

    Fields:
        status:
            Type: str
            Unit: dimensionless
            Meaning: Aggregation status.
            Required: yes
            Default: none
            Valid range: completed_heat_flow_aggregation.
        time_interval_s:
            Type: float
            Unit: s
            Meaning: Constant calculation interval length.
            Required: yes
            Default: none
            Valid range: 0 < value <= 3600.
        time_interval_h:
            Type: float
            Unit: h
            Meaning: Constant calculation interval length in hours.
            Required: yes
            Default: none
            Valid range: > 0.
        step_count:
            Type: int
            Unit: count
            Meaning: Number of heat-flow samples included in the aggregation.
            Required: yes
            Default: none
            Valid range: >= 0.
        signed_energy_kwh:
            Type: float
            Unit: kWh
            Meaning: Algebraic W-to-kWh integration of the supplied heat-flow sequence.
            Required: yes
            Default: none
            Valid range: finite real number.
        heating_energy_kwh:
            Type: float
            Unit: kWh
            Meaning: Integrated positive sensible heat-flow energy.
            Required: yes
            Default: none
            Valid range: >= 0.
        cooling_energy_kwh:
            Type: float
            Unit: kWh
            Meaning: Integrated magnitude of negative sensible heat-flow energy.
            Required: yes
            Default: none
            Valid range: >= 0.
        maximum_load_w:
            Type: float | None
            Unit: W
            Meaning: Maximum supplied heat-flow value in the sequence.
            Required: yes
            Default: none
            Valid range: finite real number or None for empty sequence.
        minimum_load_w:
            Type: float | None
            Unit: W
            Meaning: Minimum supplied heat-flow value in the sequence.
            Required: yes
            Default: none
            Valid range: finite real number or None for empty sequence.
        peak_heating_load_w:
            Type: float
            Unit: W
            Meaning: Largest positive load, or zero if no positive load exists.
            Required: yes
            Default: none
            Valid range: >= 0.
        peak_cooling_load_w:
            Type: float
            Unit: W
            Meaning: Most negative cooling load, or zero if no negative load exists.
            Required: yes
            Default: none
            Valid range: <= 0.
        peak_cooling_load_magnitude_w:
            Type: float
            Unit: W
            Meaning: Magnitude of the most negative cooling load.
            Required: yes
            Default: none
            Valid range: >= 0.
        mean_load_w:
            Type: float | None
            Unit: W
            Meaning: Arithmetic mean of the supplied heat-flow sequence.
            Required: yes
            Default: none
            Valid range: finite real number or None for empty sequence.
        heating_step_count:
            Type: int
            Unit: count
            Meaning: Count of positive-load steps.
            Required: yes
            Default: none
            Valid range: >= 0.
        cooling_step_count:
            Type: int
            Unit: count
            Meaning: Count of negative-load steps.
            Required: yes
            Default: none
            Valid range: >= 0.
        zero_load_step_count:
            Type: int
            Unit: count
            Meaning: Count of zero-load steps.
            Required: yes
            Default: none
            Valid range: >= 0.
        notes:
            Type: list[str]
            Unit: dimensionless
            Meaning: Audit notes for the aggregation.
            Required: yes
            Default: none
            Valid range: List of strings.

    Validation:
        - time_interval_s shall be finite and within the hourly/subhourly range.
        - All heat-flow values shall be finite.
        - heating_energy_kwh and cooling_energy_kwh are non-negative separated magnitudes.

    Used by:
        - standard_core.time_series_aggregation.aggregate_sensible_heat_flows_c
        - standard_core.time_series_aggregation.aggregate_hourly_load_control_time_series_c
    """

    status: str
    time_interval_s: float
    time_interval_h: float
    step_count: int
    signed_energy_kwh: float
    heating_energy_kwh: float
    cooling_energy_kwh: float
    maximum_load_w: float | None
    minimum_load_w: float | None
    peak_heating_load_w: float
    peak_cooling_load_w: float
    peak_cooling_load_magnitude_w: float
    mean_load_w: float | None
    heating_step_count: int
    cooling_step_count: int
    zero_load_step_count: int
    notes: list[str]


@dataclass(frozen=True)
class HourlyLoadControlAggregationResult:
    """
    Summary:
        Aggregated report result for an hourly/subhourly load-control time-series calculation.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 5.1, 6.1, 6.2, 6.4.7.2, 6.4.7.3 and 7.1
        Table/Equation: Table 2 output data, calculation-step separation and calculation report requirement
        Audit ID: TB-52017-004; CL-52017-017; CL-52017-018; CL-52017-022; CL-52017-023; CL-52017-026

    Fields:
        status:
            Type: str
            Unit: dimensionless
            Meaning: Aggregation status.
            Required: yes
            Default: none
            Valid range: completed_hourly_load_control_aggregation.
        include_initialization_in_totals:
            Type: bool
            Unit: dimensionless
            Meaning: Whether warm-up/initialization steps were included in aggregate totals.
            Required: yes
            Default: none
            Valid range: True or False.
        initialization_step_count:
            Type: int
            Unit: count
            Meaning: Number of initialization/warm-up steps in the source result.
            Required: yes
            Default: none
            Valid range: >= 0.
        actual_step_count:
            Type: int
            Unit: count
            Meaning: Number of actual calculation-period steps in the source result.
            Required: yes
            Default: none
            Valid range: >= 0.
        included_step_count:
            Type: int
            Unit: count
            Meaning: Number of steps included in the aggregate energy and peak calculations.
            Required: yes
            Default: none
            Valid range: >= 0.
        excluded_initialization_step_count:
            Type: int
            Unit: count
            Meaning: Number of initialization steps excluded from the aggregate totals.
            Required: yes
            Default: none
            Valid range: >= 0.
        actual_period:
            Type: HeatFlowAggregationResult
            Unit: dimensionless
            Meaning: Aggregation over actual-period steps only.
            Required: yes
            Default: none
            Valid range: Valid HeatFlowAggregationResult.
        reported_totals:
            Type: HeatFlowAggregationResult
            Unit: dimensionless
            Meaning: Aggregation over reported totals, with initialization included only if explicitly requested.
            Required: yes
            Default: none
            Valid range: Valid HeatFlowAggregationResult.
        initialization_period:
            Type: HeatFlowAggregationResult
            Unit: dimensionless
            Meaning: Aggregation over initialization/warm-up steps only.
            Required: yes
            Default: none
            Valid range: Valid HeatFlowAggregationResult.
        notes:
            Type: list[str]
            Unit: dimensionless
            Meaning: Audit notes for initialization exclusion and unit conversion.
            Required: yes
            Default: none
            Valid range: List of strings.

    Validation:
        - Source time-series result shall already be a completed hourly/subhourly load-control run.
        - Initialization and actual-period steps remain separately aggregated.
        - W-to-kWh conversion uses the explicit time interval only.

    Used by:
        - standard_core.time_series_aggregation.aggregate_hourly_load_control_time_series_c
        - standard_core.runner_support.run_case_file
    """

    status: str
    include_initialization_in_totals: bool
    initialization_step_count: int
    actual_step_count: int
    included_step_count: int
    excluded_initialization_step_count: int
    actual_period: HeatFlowAggregationResult
    reported_totals: HeatFlowAggregationResult
    initialization_period: HeatFlowAggregationResult
    notes: list[str]


def aggregate_sensible_heat_flows_c(heat_flows_w: Sequence[float], time_interval_s: float) -> HeatFlowAggregationResult:
    """
    Summary:
        Integrate a constant-interval sensible heat-flow sequence from W to kWh and derive peak-load statistics.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 5.1, 6.1, 6.2 and 7.1
        Annex: None
        Equation/Table: Table 2 time-series heat-load output and calculation report requirement
        Audit ID: TB-52017-004; CL-52017-017; CL-52017-018; CL-52017-026
        Normative status: normative output/report support with explicit package post-processing

    Mathematical form:
        E_signed_kWh = sum(P_i) * dt_h / 1000; E_heat_kWh = sum(max(P_i,0))*dt_h/1000; E_cool_kWh = sum(max(-P_i,0))*dt_h/1000.

    Parameters:
        heat_flows_w:
            Type: Sequence[float]
            Unit: W
            Meaning: Sensible heat-flow values for constant-length time intervals.
            Valid range: Finite real numbers; positive values indicate heating/supplied heat and negative values indicate cooling/extracted heat.
            Source: ISO 52017-1 Table 2 heat-load output or package load-control solver
        time_interval_s:
            Type: float
            Unit: s
            Meaning: Constant calculation interval length used by the heat-flow sequence.
            Valid range: 0 < value <= 3600.
            Source: user input or calculation driver

    Returns:
        Type: HeatFlowAggregationResult
        Unit: dimensionless
        Meaning: Integrated signed/heating/cooling energy and peak-load statistics.

    Assumptions:
        - Each heat-flow value is the mean heat-flow rate over one constant interval.
        - No calendar weighting or variable time-step correction is applied.

    Sign convention:
        - Positive heat flow is treated as heating/supplied sensible load.
        - Negative heat flow is treated as cooling/extracted sensible load; cooling_energy_kwh is reported as a positive magnitude.

    Unit convention:
        - W is integrated to Wh using dt_h and divided by 1000 to obtain kWh.
        - The conversion is explicit and not hidden inside the load-control solver.

    Applicability:
        - Applicable to hourly or subhourly sensible heat-load time series with constant interval length.

    Limitations:
        - Does not aggregate latent moisture loads or variable-interval time series.
        - Does not perform monthly, seasonal or calendar grouping.

    Raises:
        ValueError: If time_interval_s is outside the hourly/subhourly range or any heat-flow value is non-finite.

    Examples:
        >>> r = aggregate_sensible_heat_flows_c([1000.0, -500.0], 3600.0)
        >>> (r.heating_energy_kwh, r.cooling_energy_kwh, r.signed_energy_kwh)
        (1.0, 0.5, 0.5)

    Tests:
        Unit tests:
            - tests/test_time_series_aggregation.py::test_aggregate_sensible_heat_flows_splits_heating_and_cooling_energy
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not _finite(time_interval_s) or float(time_interval_s) <= 0.0 or float(time_interval_s) > 3600.0:
        raise ValueError("time_interval_s must be finite and within hourly/subhourly range 0 < dt <= 3600 s.")
    values = [float(value) for value in heat_flows_w]
    if any(not _finite(value) for value in values):
        raise ValueError("All heat-flow values must be finite.")
    dt_h = float(time_interval_s) / 3600.0
    signed_energy_kwh = sum(values) * dt_h / 1000.0
    heating_values = [max(value, 0.0) for value in values]
    cooling_values = [min(value, 0.0) for value in values]
    heating_energy_kwh = sum(heating_values) * dt_h / 1000.0
    cooling_energy_kwh = sum(-value for value in cooling_values) * dt_h / 1000.0
    maximum = max(values) if values else None
    minimum = min(values) if values else None
    peak_heating = max(heating_values) if heating_values else 0.0
    peak_cooling = min(cooling_values) if cooling_values else 0.0
    mean = sum(values) / len(values) if values else None
    return HeatFlowAggregationResult(
        status="completed_heat_flow_aggregation",
        time_interval_s=float(time_interval_s),
        time_interval_h=dt_h,
        step_count=len(values),
        signed_energy_kwh=signed_energy_kwh,
        heating_energy_kwh=heating_energy_kwh,
        cooling_energy_kwh=cooling_energy_kwh,
        maximum_load_w=maximum,
        minimum_load_w=minimum,
        peak_heating_load_w=peak_heating,
        peak_cooling_load_w=peak_cooling,
        peak_cooling_load_magnitude_w=abs(peak_cooling),
        mean_load_w=mean,
        heating_step_count=sum(1 for value in values if value > 0.0),
        cooling_step_count=sum(1 for value in values if value < 0.0),
        zero_load_step_count=sum(1 for value in values if value == 0.0),
        notes=["Energy is integrated from mean heat-flow values using the explicit constant time interval."],
    )


def aggregate_hourly_load_control_time_series_c(time_series_result: HourlyLoadControlTimeSeriesResult, include_initialization_in_totals: bool = False) -> HourlyLoadControlAggregationResult:
    """
    Summary:
        Aggregate hourly/subhourly load-control results into actual-period and reported-total energy/load summaries.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 5.1, 6.1, 6.2, 6.4.7.2, 6.4.7.3 and 7.1
        Annex: None
        Equation/Table: Table 2 heat-load outputs, calculation-step separation and calculation report requirement
        Audit ID: TB-52017-004; CL-52017-017; CL-52017-018; CL-52017-022; CL-52017-023; CL-52017-026
        Normative status: normative output/report support with explicit package aggregation

    Mathematical form:
        actual aggregation = aggregate(actual loads); initialization aggregation = aggregate(initialization loads); reported totals include actual loads plus initialization loads only when explicitly requested.

    Parameters:
        time_series_result:
            Type: HourlyLoadControlTimeSeriesResult
            Unit: dimensionless
            Meaning: Completed v0.14 hourly/subhourly load-control result.
            Valid range: Result from run_hourly_load_control_time_series_c with finite loads.
            Source: standard_core.hourly_driver.run_hourly_load_control_time_series_c
        include_initialization_in_totals:
            Type: bool
            Unit: dimensionless
            Meaning: Whether initialization/warm-up heat flows shall be included in reported aggregate totals.
            Valid range: True or False.
            Source: explicit input configuration

    Returns:
        Type: HourlyLoadControlAggregationResult
        Unit: dimensionless
        Meaning: Actual-period, initialization-period and reported-total aggregation payload.

    Assumptions:
        - The source result used one constant time interval for every step.
        - Initialization/warm-up results are excluded from reported totals unless include_initialization_in_totals is True.

    Sign convention:
        - Positive sensible load is heating/supplied heat.
        - Negative sensible load is cooling/extracted heat; cooling energy is reported as a positive magnitude.

    Unit convention:
        - Heat flows are W and energies are kWh.
        - The time interval is taken from the source time-series result in seconds.

    Applicability:
        - Applicable to package hourly/subhourly load-control results where post-processing and reporting are needed.

    Limitations:
        - Does not group by month, season, occupancy, system mode or calendar labels.
        - Does not aggregate latent humidification/dehumidification moisture loads.

    Raises:
        ValueError: If the source result status or loads are invalid.

    Examples:
        >>> from .coefficient_builder import AirBalanceInput, InternalSurfaceBalanceInput
        >>> from .load_control import SensibleLoadControlInput
        >>> from .hourly_driver import HourlyLoadControlTimeStepInput, HourlyLoadControlTimeSeriesInput, run_hourly_load_control_time_series_c
        >>> s = [InternalSurfaceBalanceInput(1, 10.0, 2.0, 1.0, -20.0)]
        >>> a = AirBalanceInput(known_heat_flow_to_air_w=500.0, additional_air_temperature_coefficient_w_k=-50.0)
        >>> c = SensibleLoadControlInput('air_temperature', 20.0, 1.0, 0.0)
        >>> step = HourlyLoadControlTimeStepInput(0, 'h0', s, a, c)
        >>> series = run_hourly_load_control_time_series_c(HourlyLoadControlTimeSeriesInput(3600.0, [step]))
        >>> aggregate_hourly_load_control_time_series_c(series).actual_step_count
        1

    Tests:
        Unit tests:
            - tests/test_time_series_aggregation.py::test_aggregate_hourly_time_series_excludes_initialization_by_default
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if time_series_result.status != "completed_hourly_load_control_time_series":
        raise ValueError("time_series_result must have status completed_hourly_load_control_time_series.")
    actual_loads = [item.applied_sensible_load_w for item in time_series_result.actual_time_step_results]
    initialization_loads = [item.applied_sensible_load_w for item in time_series_result.initialization_step_results]
    actual = aggregate_sensible_heat_flows_c(actual_loads, time_series_result.time_interval_s)
    initialization = aggregate_sensible_heat_flows_c(initialization_loads, time_series_result.time_interval_s)
    included_loads = list(actual_loads)
    excluded_initialization = len(initialization_loads)
    if include_initialization_in_totals:
        included_loads = list(initialization_loads) + included_loads
        excluded_initialization = 0
    totals = aggregate_sensible_heat_flows_c(included_loads, time_series_result.time_interval_s)
    notes = [
        "Actual-period and initialization/warm-up loads are aggregated separately.",
        "Initialization loads are excluded from reported totals unless explicitly requested.",
    ]
    if include_initialization_in_totals:
        notes.append("Initialization/warm-up loads were explicitly included in reported totals.")
    return HourlyLoadControlAggregationResult(
        status="completed_hourly_load_control_aggregation",
        include_initialization_in_totals=bool(include_initialization_in_totals),
        initialization_step_count=len(initialization_loads),
        actual_step_count=len(actual_loads),
        included_step_count=len(included_loads),
        excluded_initialization_step_count=excluded_initialization,
        actual_period=actual,
        reported_totals=totals,
        initialization_period=initialization,
        notes=notes,
    )


def heat_flow_aggregation_result_to_dict(result: HeatFlowAggregationResult) -> dict[str, Any]:
    """
    Summary:
        Serialize a heat-flow aggregation result to a JSON-compatible dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement
        Audit ID: CL-52017-026
        Normative status: normative report support

    Mathematical form:
        HeatFlowAggregationResult -> dict

    Parameters:
        result:
            Type: HeatFlowAggregationResult
            Unit: dimensionless
            Meaning: Aggregation result to serialize.
            Valid range: Valid HeatFlowAggregationResult.
            Source: standard_core.time_series_aggregation.aggregate_sensible_heat_flows_c

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-compatible aggregation payload.

    Assumptions:
        - The result has already passed aggregation validation.

    Sign convention:
        - Heat-flow and energy signs are serialized without modification.

    Unit convention:
        - Values retain the units documented in the dataclass fields.

    Applicability:
        - Use in machine-readable case outputs and reports.

    Limitations:
        - Does not round numerical values.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> d = heat_flow_aggregation_result_to_dict(aggregate_sensible_heat_flows_c([1000.0], 3600.0))
        >>> d['heating_energy_kwh']
        1.0

    Tests:
        Unit tests:
            - tests/test_time_series_aggregation.py::test_aggregation_serialization_contains_units_and_counts
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return {
        "status": result.status,
        "time_interval_s": result.time_interval_s,
        "time_interval_h": result.time_interval_h,
        "step_count": result.step_count,
        "signed_energy_kwh": result.signed_energy_kwh,
        "heating_energy_kwh": result.heating_energy_kwh,
        "cooling_energy_kwh": result.cooling_energy_kwh,
        "maximum_load_w": result.maximum_load_w,
        "minimum_load_w": result.minimum_load_w,
        "peak_heating_load_w": result.peak_heating_load_w,
        "peak_cooling_load_w": result.peak_cooling_load_w,
        "peak_cooling_load_magnitude_w": result.peak_cooling_load_magnitude_w,
        "mean_load_w": result.mean_load_w,
        "heating_step_count": result.heating_step_count,
        "cooling_step_count": result.cooling_step_count,
        "zero_load_step_count": result.zero_load_step_count,
        "notes": list(result.notes),
        "units": {
            "time_interval_s": "s",
            "time_interval_h": "h",
            "load": "W",
            "energy": "kWh",
        },
    }


def hourly_load_control_aggregation_result_to_dict(result: HourlyLoadControlAggregationResult) -> dict[str, Any]:
    """
    Summary:
        Serialize an hourly/subhourly load-control aggregation result to a JSON-compatible dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement
        Audit ID: CL-52017-026
        Normative status: normative report support

    Mathematical form:
        HourlyLoadControlAggregationResult -> dict

    Parameters:
        result:
            Type: HourlyLoadControlAggregationResult
            Unit: dimensionless
            Meaning: Aggregation result to serialize.
            Valid range: Valid HourlyLoadControlAggregationResult.
            Source: standard_core.time_series_aggregation.aggregate_hourly_load_control_time_series_c

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-compatible actual, initialization and reported-total aggregation payload.

    Assumptions:
        - The result was generated from a completed time-series driver result.

    Sign convention:
        - Positive heating and negative cooling sign conventions are preserved.

    Unit convention:
        - Load values are W and energy values are kWh.

    Applicability:
        - Use in run_case.py outputs and final package reports for v0.14.

    Limitations:
        - Does not include monthly or calendar grouping.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> a = aggregate_sensible_heat_flows_c([1000.0], 3600.0)
        >>> r = HourlyLoadControlAggregationResult('completed_hourly_load_control_aggregation', False, 0, 1, 1, 0, a, a, aggregate_sensible_heat_flows_c([], 3600.0), [])
        >>> hourly_load_control_aggregation_result_to_dict(r)['actual_step_count']
        1

    Tests:
        Unit tests:
            - tests/test_time_series_aggregation.py::test_aggregation_serialization_contains_units_and_counts
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return {
        "status": result.status,
        "include_initialization_in_totals": result.include_initialization_in_totals,
        "initialization_step_count": result.initialization_step_count,
        "actual_step_count": result.actual_step_count,
        "included_step_count": result.included_step_count,
        "excluded_initialization_step_count": result.excluded_initialization_step_count,
        "actual_period": heat_flow_aggregation_result_to_dict(result.actual_period),
        "reported_totals": heat_flow_aggregation_result_to_dict(result.reported_totals),
        "initialization_period": heat_flow_aggregation_result_to_dict(result.initialization_period),
        "notes": list(result.notes),
    }


def time_series_aggregation_report_markdown_c(case_id: str, aggregation_result: HourlyLoadControlAggregationResult) -> str:
    """
    Summary:
        Create a human-readable markdown report for hourly/subhourly sensible-load aggregation results.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement
        Audit ID: CL-52017-026
        Normative status: normative report support

    Mathematical form:
        aggregation payload -> markdown summary table

    Parameters:
        case_id:
            Type: str
            Unit: dimensionless
            Meaning: User-facing case identifier used in the report title.
            Valid range: Non-empty string.
            Source: input case file
        aggregation_result:
            Type: HourlyLoadControlAggregationResult
            Unit: dimensionless
            Meaning: Aggregated sensible-load result to report.
            Valid range: Valid HourlyLoadControlAggregationResult.
            Source: standard_core.time_series_aggregation.aggregate_hourly_load_control_time_series_c

    Returns:
        Type: str
        Unit: dimensionless
        Meaning: Markdown report body.

    Assumptions:
        - The aggregation result has already separated initialization and actual-period steps.

    Sign convention:
        - Positive load is reported as heating; negative load is reported as cooling.

    Unit convention:
        - Energy is reported in kWh and load in W.

    Applicability:
        - Use in run_case.py reports for v0.14 time-series post-processing.

    Limitations:
        - The report does not include charts or calendar-grouped tables.

    Raises:
        ValueError: If case_id is empty.

    Examples:
        >>> a = aggregate_sensible_heat_flows_c([1000.0], 3600.0)
        >>> r = HourlyLoadControlAggregationResult('completed_hourly_load_control_aggregation', False, 0, 1, 1, 0, a, a, aggregate_sensible_heat_flows_c([], 3600.0), [])
        >>> '# Time-series aggregation report' in time_series_aggregation_report_markdown_c('case', r)
        True

    Tests:
        Unit tests:
            - tests/test_time_series_aggregation.py::test_aggregation_markdown_report_contains_key_values
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not case_id:
        raise ValueError("case_id must be a non-empty string.")
    actual = aggregation_result.actual_period
    totals = aggregation_result.reported_totals
    initialization = aggregation_result.initialization_period
    return "\n".join([
        f"# Time-series aggregation report - {case_id}",
        "",
        "Model scope: ISO 52017-1 generic hourly/subhourly sensible-load post-processing support.",
        "",
        f"Initialization included in reported totals: `{aggregation_result.include_initialization_in_totals}`",
        f"Initialization steps: `{aggregation_result.initialization_step_count}`",
        f"Actual steps: `{aggregation_result.actual_step_count}`",
        f"Included steps in reported totals: `{aggregation_result.included_step_count}`",
        "",
        "## Actual period",
        "",
        f"- Heating energy: `{actual.heating_energy_kwh}` kWh",
        f"- Cooling energy magnitude: `{actual.cooling_energy_kwh}` kWh",
        f"- Signed energy: `{actual.signed_energy_kwh}` kWh",
        f"- Peak heating load: `{actual.peak_heating_load_w}` W",
        f"- Peak cooling load: `{actual.peak_cooling_load_w}` W",
        "",
        "## Reported totals",
        "",
        f"- Heating energy: `{totals.heating_energy_kwh}` kWh",
        f"- Cooling energy magnitude: `{totals.cooling_energy_kwh}` kWh",
        f"- Signed energy: `{totals.signed_energy_kwh}` kWh",
        f"- Peak heating load: `{totals.peak_heating_load_w}` W",
        f"- Peak cooling load: `{totals.peak_cooling_load_w}` W",
        "",
        "## Initialization period",
        "",
        f"- Heating energy: `{initialization.heating_energy_kwh}` kWh",
        f"- Cooling energy magnitude: `{initialization.cooling_energy_kwh}` kWh",
        f"- Signed energy: `{initialization.signed_energy_kwh}` kWh",
        "",
        "Notes:",
        *[f"- {note}" for note in aggregation_result.notes],
        "",
    ])


def _finite(value: float | int | None) -> bool:
    return value is not None and isfinite(float(value))
