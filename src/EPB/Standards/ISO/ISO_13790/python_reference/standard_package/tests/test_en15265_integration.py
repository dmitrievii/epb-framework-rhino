from iso13790.en15265_integration import run_en15265_self_checks, en15265_integration_status


def test_en15265_integration_scaffold_self_checks():
    result = run_en15265_self_checks()
    assert result["all_checks_pass"] is True
    assert len(result["required_columns"]) == 6


def test_en15265_status_without_data_is_non_ready():
    status = en15265_integration_status("data/en15265/definitely_missing.csv")
    assert status["data_file_present"] is False
    assert status["ready_for_annex_j_simple_hourly_reproduction"] is False
