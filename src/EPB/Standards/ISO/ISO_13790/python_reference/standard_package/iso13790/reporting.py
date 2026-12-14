"""ISO 13790:2008 Clause 15 reporting helpers.

Implemented source references
-----------------------------
- Clause 15.1: report purpose, traceability, standardized input handling and
  error-analysis requirement outside regulatory standardized-input use.
- Clause 15.2: required input data and justification fields.
- Clause 15.3.1.1: result reporting for monthly/seasonal methods.
- Clause 15.3.1.2: result reporting for simple-hourly/detailed simulation
  methods and the three-extra-calculation decomposition helper.
- Clause 15.3.2: whole-building annual energy-use reporting.

Audit notes
-----------
Clause 15 contains no numbered equations. It is implemented as report schemas,
validation helpers and deterministic extraction/decomposition helpers. The
module deliberately validates presence and traceability rather than calculating
new energy balances.
"""
from __future__ import annotations

from dataclasses import dataclass, field
from math import isfinite
from typing import Any, Literal, Mapping, Sequence


class Clause15ValueError(ValueError):
    """Raised when Clause 15 report data are invalid."""


CalculationMethod = Literal["monthly", "seasonal", "simple_hourly", "detailed_simulation"]
DimensionSystem = Literal["internal", "external", "overall_internal"]
Mode = Literal["heating", "cooling"]

IMPLEMENTED_CLAUSE_15_EQUATION_IDS: set[str] = set()
IMPLEMENTED_CLAUSE_15_TABLE_IDS: set[str] = set()

CLAUSE_15_INPUT_REQUIRED_FIELDS: tuple[str, ...] = (
    "standard_reference",
    "calculation_purpose",
    "building_description",
    "construction_description",
    "location_description",
    "zone_partitioning",
    "dimension_system",
    "calculation_method",
    "thermal_bridge_treatment",
    "zone_monthly_parameters",
)

CLAUSE_15_MONTHLY_SEASONAL_RESULT_FIELDS_BY_MODE: dict[str, tuple[str, ...]] = {
    "heating": (
        "q_tr",
        "q_ve",
        "q_int",
        "q_sol",
        "q_nd_heating",
        "energy_use_heating_by_carrier",
        "ventilation_energy_use_heating_mode_by_carrier",
    ),
    "cooling": (
        "q_tr",
        "q_ve",
        "q_int",
        "q_sol",
        "q_nd_cooling",
        "energy_use_cooling_by_carrier",
        "ventilation_energy_use_cooling_mode_by_carrier",
    ),
}

CLAUSE_15_DYNAMIC_RESULT_FIELDS: tuple[str, ...] = (
    "q_ht_total",
    "q_gn_total",
    "q_nd_heating",
    "q_nd_cooling",
    "energy_use_heating_by_carrier",
    "energy_use_cooling_by_carrier",
    "ventilation_energy_use_by_carrier",
)


@dataclass(frozen=True)
class ReportInputData:
    """Minimum Clause 15.2 input-report record."""

    standard_reference: str
    calculation_purpose: str
    building_description: str
    construction_description: str
    location_description: str
    zone_partitioning: Mapping[str, Sequence[str]]
    dimension_system: DimensionSystem
    calculation_method: CalculationMethod
    thermal_bridge_treatment: str
    zone_monthly_parameters: Mapping[str, Mapping[str, Any]]
    fixed_heating_season_length_days: float | None = None
    fixed_cooling_season_length_days: float | None = None
    input_data_sources: Mapping[str, str] = field(default_factory=dict)
    input_accuracy_estimates: Mapping[str, str] = field(default_factory=dict)
    standardized_regulatory_inputs: bool = False
    error_analysis: Mapping[str, Any] | None = None


@dataclass(frozen=True)
class ZonePeriodResult:
    """Clause 15.3.1 result record for one zone and one month/season."""

    zone_id: str
    period: str
    method: CalculationMethod
    heating: Mapping[str, Any] = field(default_factory=dict)
    cooling: Mapping[str, Any] = field(default_factory=dict)
    dynamic: Mapping[str, Any] = field(default_factory=dict)


@dataclass(frozen=True)
class WholeBuildingReport:
    """Clause 15.3.2 whole-building result record."""

    annual_energy_use_heating_by_carrier: Mapping[str, float]
    annual_energy_use_cooling_by_carrier: Mapping[str, float]
    table_14_details: Sequence[Mapping[str, Any]] = field(default_factory=tuple)
    additional_national_information: Mapping[str, Any] = field(default_factory=dict)


def _finite_non_negative_mapping(name: str, values: Mapping[str, float]) -> None:
    for key, value in values.items():
        if not isfinite(float(value)) or float(value) < 0.0:
            raise Clause15ValueError(f"{name}[{key!r}] must be finite and non-negative, got {value!r}")


def validate_input_data_report(data: ReportInputData) -> dict[str, Any]:
    """Validate the minimum Clause 15.2 input-report obligations."""

    issues: list[str] = []
    if data.standard_reference.strip() != "ISO 13790:2008":
        issues.append("standard_reference must be 'ISO 13790:2008'")
    for attr in (
        "calculation_purpose",
        "building_description",
        "construction_description",
        "location_description",
        "thermal_bridge_treatment",
    ):
        if not str(getattr(data, attr)).strip():
            issues.append(f"{attr} must be provided")
    if data.dimension_system not in {"internal", "external", "overall_internal"}:
        issues.append("dimension_system must be internal, external or overall_internal")
    if data.calculation_method not in {"monthly", "seasonal", "simple_hourly", "detailed_simulation"}:
        issues.append("calculation_method is invalid")
    if data.calculation_method == "seasonal" and (
        data.fixed_heating_season_length_days is None and data.fixed_cooling_season_length_days is None
    ):
        issues.append("seasonal method requires at least one fixed season length")
    if not data.zone_partitioning:
        issues.append("zone_partitioning must be provided")
    if not data.zone_monthly_parameters:
        issues.append("zone_monthly_parameters must be provided")
    if not data.input_data_sources:
        issues.append("input_data_sources should list and justify input data")
    if not data.standardized_regulatory_inputs:
        if not data.input_accuracy_estimates:
            issues.append("non-regulatory/non-standardized input use requires input accuracy estimates")
        if data.error_analysis is None:
            issues.append("non-regulatory/non-standardized input use requires error analysis")
    return {"valid": not issues, "issues": issues}


def validate_zone_period_result(result: ZonePeriodResult) -> dict[str, Any]:
    """Validate Clause 15.3.1 result fields for one zone/period."""

    issues: list[str] = []
    if not result.zone_id:
        issues.append("zone_id must be provided")
    if not result.period:
        issues.append("period must be provided")
    if result.method in {"monthly", "seasonal"}:
        for mode, required in CLAUSE_15_MONTHLY_SEASONAL_RESULT_FIELDS_BY_MODE.items():
            block = result.heating if mode == "heating" else result.cooling
            missing = [key for key in required if key not in block]
            if missing:
                issues.append(f"{mode} result missing fields: {missing}")
    elif result.method in {"simple_hourly", "detailed_simulation"}:
        missing = [key for key in CLAUSE_15_DYNAMIC_RESULT_FIELDS if key not in result.dynamic]
        if missing:
            issues.append(f"dynamic/simple-hourly result missing fields: {missing}")
    else:
        issues.append("invalid calculation method")
    return {"valid": not issues, "issues": issues}


def validate_whole_building_report(report: WholeBuildingReport) -> dict[str, Any]:
    """Validate Clause 15.3.2 whole-building annual report fields."""

    issues: list[str] = []
    if not report.annual_energy_use_heating_by_carrier:
        issues.append("annual_energy_use_heating_by_carrier must be provided")
    if not report.annual_energy_use_cooling_by_carrier:
        issues.append("annual_energy_use_cooling_by_carrier must be provided")
    try:
        _finite_non_negative_mapping("annual_energy_use_heating_by_carrier", report.annual_energy_use_heating_by_carrier)
        _finite_non_negative_mapping("annual_energy_use_cooling_by_carrier", report.annual_energy_use_cooling_by_carrier)
    except Clause15ValueError as exc:
        issues.append(str(exc))
    if not report.table_14_details:
        issues.append("table_14_details should be provided for single-zone or multi-zone buildings")
    return {"valid": not issues, "issues": issues}


def dynamic_method_heat_transfer_from_case1(q_h_nd_1: float, q_c_nd_1: float) -> dict[str, float]:
    """Clause 15.3.1.2 decomposition: approximate heat transfer from Case 1.

    Case 1 is the normal calculation with zero internal and solar gains. The
    standard gives the approximation ``Q_H,ht = Q_H,nd,1`` and
    ``Q_C,ht = Q_C,nd,1`` for detailed/dynamic methods where separate heat
    transfer and gains are otherwise difficult to extract.
    """

    for name, value in {"q_h_nd_1": q_h_nd_1, "q_c_nd_1": q_c_nd_1}.items():
        if not isfinite(float(value)):
            raise Clause15ValueError(f"{name} must be finite")
    return {"q_h_ht": float(q_h_nd_1), "q_c_ht": float(q_c_nd_1)}


def dynamic_method_gains_from_cases(q_h_nd_3: float, q_h_nd_2: float, q_c_nd_3: float, q_c_nd_2: float) -> dict[str, float]:
    """Clause 15.3.1.2 decomposition: approximate heat gains from Cases 2/3."""

    values = {"q_h_nd_3": q_h_nd_3, "q_h_nd_2": q_h_nd_2, "q_c_nd_3": q_c_nd_3, "q_c_nd_2": q_c_nd_2}
    for name, value in values.items():
        if not isfinite(float(value)):
            raise Clause15ValueError(f"{name} must be finite")
    return {"q_h_gn": float(q_h_nd_3) - float(q_h_nd_2), "q_c_gn": float(q_c_nd_3) - float(q_c_nd_2)}


def build_report_payload(
    *,
    input_data: ReportInputData,
    zone_results: Sequence[ZonePeriodResult],
    whole_building: WholeBuildingReport,
) -> dict[str, Any]:
    """Build a machine-readable Clause 15 report payload with validation."""

    input_validation = validate_input_data_report(input_data)
    zone_validations = [validate_zone_period_result(r) for r in zone_results]
    whole_validation = validate_whole_building_report(whole_building)
    return {
        "standard_reference": input_data.standard_reference,
        "input_data": input_data,
        "zone_results": tuple(zone_results),
        "whole_building": whole_building,
        "validation": {
            "input_data": input_validation,
            "zone_results": zone_validations,
            "whole_building": whole_validation,
            "valid": input_validation["valid"] and all(v["valid"] for v in zone_validations) and whole_validation["valid"],
        },
    }


def report_payload_to_markdown(payload: Mapping[str, Any]) -> str:
    """Render a compact markdown report from ``build_report_payload`` output."""

    input_data: ReportInputData = payload["input_data"]
    whole: WholeBuildingReport = payload["whole_building"]
    validation = payload["validation"]
    lines: list[str] = []
    lines.append("# ISO 13790:2008 Clause 15 calculation report\n\n")
    lines.append(f"- Valid report payload: {validation['valid']}\n")
    lines.append(f"- Purpose: {input_data.calculation_purpose}\n")
    lines.append(f"- Calculation method: {input_data.calculation_method}\n")
    lines.append(f"- Dimension system: {input_data.dimension_system}\n")
    lines.append(f"- Thermal bridge treatment: {input_data.thermal_bridge_treatment}\n")
    lines.append("\n## Whole-building annual energy use\n")
    lines.append("\n### Heating by carrier\n")
    for carrier, value in whole.annual_energy_use_heating_by_carrier.items():
        lines.append(f"- {carrier}: {value}\n")
    lines.append("\n### Cooling by carrier\n")
    for carrier, value in whole.annual_energy_use_cooling_by_carrier.items():
        lines.append(f"- {carrier}: {value}\n")
    lines.append("\n## Validation issues\n")
    for group, item in validation.items():
        if group == "valid":
            continue
        if isinstance(item, list):
            for idx, sub in enumerate(item):
                if not sub["valid"]:
                    lines.append(f"- {group}[{idx}]: {sub['issues']}\n")
        elif not item["valid"]:
            lines.append(f"- {group}: {item['issues']}\n")
    return "".join(lines)


def example_valid_report_payload() -> dict[str, Any]:
    """Small deterministic Clause 15 report example used in tests and main report."""

    input_data = ReportInputData(
        standard_reference="ISO 13790:2008",
        calculation_purpose="audit validation example",
        building_description="single-zone test building",
        construction_description="synthetic construction data for schema validation",
        location_description="synthetic location",
        zone_partitioning={"Z1": ("S1",)},
        dimension_system="internal",
        calculation_method="monthly",
        thermal_bridge_treatment="explicit linear and point thermal bridges",
        zone_monthly_parameters={"Z1": {"Htr": 100.0, "Hve": 30.0, "As": 80.0, "Cm": 8000000.0}},
        input_data_sources={"Htr": "Clause 8 test data", "Hve": "Clause 9 test data"},
        input_accuracy_estimates={},
        standardized_regulatory_inputs=True,
        error_analysis=None,
    )
    zone_result = ZonePeriodResult(
        zone_id="Z1",
        period="annual-summary",
        method="monthly",
        heating={
            "q_tr": 1000.0,
            "q_ve": 300.0,
            "q_int": 200.0,
            "q_sol": 150.0,
            "q_nd_heating": 900.0,
            "energy_use_heating_by_carrier": {"gas": 1000.0},
            "ventilation_energy_use_heating_mode_by_carrier": {"electricity": 20.0},
        },
        cooling={
            "q_tr": 200.0,
            "q_ve": 100.0,
            "q_int": 300.0,
            "q_sol": 250.0,
            "q_nd_cooling": 180.0,
            "energy_use_cooling_by_carrier": {"electricity": 70.0},
            "ventilation_energy_use_cooling_mode_by_carrier": {"electricity": 10.0},
        },
    )
    whole = WholeBuildingReport(
        annual_energy_use_heating_by_carrier={"gas": 1000.0},
        annual_energy_use_cooling_by_carrier={"electricity": 70.0},
        table_14_details=({"carrier": "gas", "service": "heating", "energy_use": 1000.0},),
    )
    return build_report_payload(input_data=input_data, zone_results=(zone_result,), whole_building=whole)


def run_clause_15_self_checks() -> dict[str, object]:
    """Run deterministic checks for Clause 15 implementation."""

    payload = example_valid_report_payload()
    heat_transfer = dynamic_method_heat_transfer_from_case1(120.0, 40.0)
    gains = dynamic_method_gains_from_cases(500.0, 350.0, 300.0, 210.0)
    markdown = report_payload_to_markdown(payload)
    invalid_input = ReportInputData(
        standard_reference="wrong",
        calculation_purpose="",
        building_description="",
        construction_description="",
        location_description="",
        zone_partitioning={},
        dimension_system="internal",
        calculation_method="monthly",
        thermal_bridge_treatment="",
        zone_monthly_parameters={},
        input_data_sources={},
        standardized_regulatory_inputs=False,
    )
    invalid = validate_input_data_report(invalid_input)
    checks = [
        {"check": "valid_example_payload_passes", "pass": payload["validation"]["valid"] is True},
        {"check": "invalid_input_payload_fails", "pass": invalid["valid"] is False and len(invalid["issues"]) >= 6},
        {"check": "monthly_required_heating_fields_count", "pass": len(CLAUSE_15_MONTHLY_SEASONAL_RESULT_FIELDS_BY_MODE["heating"]) == 7},
        {"check": "dynamic_required_fields_count", "pass": len(CLAUSE_15_DYNAMIC_RESULT_FIELDS) == 7},
        {"check": "dynamic_heat_transfer_case1_decomposition", "pass": heat_transfer == {"q_h_ht": 120.0, "q_c_ht": 40.0}},
        {"check": "dynamic_gains_case2_case3_decomposition", "pass": gains == {"q_h_gn": 150.0, "q_c_gn": 90.0}},
        {"check": "markdown_renderer_contains_clause_15_title", "pass": "Clause 15 calculation report" in markdown},
    ]
    return {
        "implemented_clause_15_equation_ids": sorted(IMPLEMENTED_CLAUSE_15_EQUATION_IDS),
        "implemented_clause_15_equation_count": len(IMPLEMENTED_CLAUSE_15_EQUATION_IDS),
        "implemented_clause_15_table_ids": sorted(IMPLEMENTED_CLAUSE_15_TABLE_IDS),
        "implemented_clause_15_table_count": len(IMPLEMENTED_CLAUSE_15_TABLE_IDS),
        "required_input_fields": CLAUSE_15_INPUT_REQUIRED_FIELDS,
        "checks": checks,
        "all_checks_pass": all(c["pass"] for c in checks),
        "sample_values": {
            "dynamic_heat_transfer_from_case1": heat_transfer,
            "dynamic_gains_from_cases": gains,
            "valid_payload_summary": payload["validation"],
        },
    }
