import pytest

from iso13790.reporting import (
    CLAUSE_15_DYNAMIC_RESULT_FIELDS,
    CLAUSE_15_MONTHLY_SEASONAL_RESULT_FIELDS_BY_MODE,
    ReportInputData,
    ZonePeriodResult,
    build_report_payload,
    dynamic_method_gains_from_cases,
    dynamic_method_heat_transfer_from_case1,
    example_valid_report_payload,
    report_payload_to_markdown,
    run_clause_15_self_checks,
    validate_input_data_report,
    validate_zone_period_result,
)


def test_valid_example_payload_and_markdown():
    payload = example_valid_report_payload()
    assert payload["validation"]["valid"] is True
    md = report_payload_to_markdown(payload)
    assert "ISO 13790:2008 Clause 15 calculation report" in md
    assert "Heating by carrier" in md


def test_invalid_input_requires_traceability_and_error_analysis():
    data = ReportInputData(
        standard_reference="ISO 13790:2008",
        calculation_purpose="audit",
        building_description="building",
        construction_description="construction",
        location_description="location",
        zone_partitioning={"Z1": ("S1",)},
        dimension_system="internal",
        calculation_method="monthly",
        thermal_bridge_treatment="explicit",
        zone_monthly_parameters={"Z1": {"Htr": 1}},
        input_data_sources={},
        standardized_regulatory_inputs=False,
    )
    validation = validate_input_data_report(data)
    assert validation["valid"] is False
    assert any("input_data_sources" in issue for issue in validation["issues"])
    assert any("error analysis" in issue for issue in validation["issues"])


def test_zone_period_result_required_fields():
    assert len(CLAUSE_15_MONTHLY_SEASONAL_RESULT_FIELDS_BY_MODE["heating"]) == 7
    assert len(CLAUSE_15_DYNAMIC_RESULT_FIELDS) == 7
    invalid = ZonePeriodResult(zone_id="Z1", period="Jan", method="monthly", heating={}, cooling={})
    result = validate_zone_period_result(invalid)
    assert result["valid"] is False
    assert any("heating" in issue for issue in result["issues"])
    assert any("cooling" in issue for issue in result["issues"])


def test_dynamic_method_decomposition_helpers():
    assert dynamic_method_heat_transfer_from_case1(10.0, 5.0) == {"q_h_ht": 10.0, "q_c_ht": 5.0}
    assert dynamic_method_gains_from_cases(100.0, 70.0, 60.0, 20.0) == {"q_h_gn": 30.0, "q_c_gn": 40.0}
    with pytest.raises(ValueError):
        dynamic_method_heat_transfer_from_case1(float("nan"), 1.0)


def test_clause_15_self_checks_pass():
    result = run_clause_15_self_checks()
    assert result["all_checks_pass"] is True
    assert result["implemented_clause_15_equation_count"] == 0
