from iso13790.annex_h import (
    QUALITY_ASPECTS,
    TABLE_H_1_ANNUAL_RMS_DEVIATIONS,
    annual_need_fraction_of_heat_transfer,
    input_uncertainty_to_need_uncertainty_range,
    measured_energy_use_ratio_warning,
    recommended_quality_aspects,
    rms_deviation_percent,
    run_annex_h_self_checks,
    should_perform_error_analysis,
    validation_scope_summary,
)


def test_table_h1_rms_deviations():
    assert len(TABLE_H_1_ANNUAL_RMS_DEVIATIONS) == 2
    assert rms_deviation_percent("heating", "Paris") == 10.0
    assert rms_deviation_percent("cooling", "Stockholm") == 7.0


def test_annex_h_error_analysis_guidance():
    assert annual_need_fraction_of_heat_transfer(30.0, 100.0) == 0.3
    assert should_perform_error_analysis(30.0, 100.0) is True
    assert should_perform_error_analysis(40.0, 100.0) is False
    assert should_perform_error_analysis(30.0, 100.0, standardized_regulatory_input=True) is False


def test_uncertainty_range_and_measured_ratio_warning():
    assert input_uncertainty_to_need_uncertainty_range(0.05, 0.75) == (0.2, 0.35000000000000003)
    assert input_uncertainty_to_need_uncertainty_range(0.05, 0.5) is None
    assert measured_energy_use_ratio_warning(120.0, 100.0)["within_annex_h_behavior_range"] is True
    assert measured_energy_use_ratio_warning(180.0, 100.0)["within_annex_h_behavior_range"] is False


def test_quality_aspects_and_validation_scope():
    keys = {q.key for q in QUALITY_ASPECTS}
    assert "transparent_internal" in keys and "robust" in keys
    regulatory = set(recommended_quality_aspects("regulatory_compliance"))
    assert {"legal_security", "verifiable", "robust"}.issubset(regulatory)
    simple_hourly = validation_scope_summary("simple_hourly")
    assert simple_hourly["hourly_results_status"] == "illustrative"
    monthly = validation_scope_summary("monthly")
    assert monthly["table_h1_rms_deviations_percent"]["heating"]["Paris"] == 10.0


def test_annex_h_self_checks_pass():
    result = run_annex_h_self_checks()
    assert result["all_checks_pass"] is True
    assert result["implemented_annex_h_equation_count"] == 0
    assert result["implemented_annex_h_table_count"] == 1
