import json
from pathlib import Path

import pytest

from standard_core.hourly_energy_need_postprocessing import (
    aggregate_hourly_energy_needs_by_month_6_5_4_2,
    hourly_load_series_to_energy_series_6_5_4_2_kwh,
    load_hourly_energy_need_postprocessing_metadata,
    split_signed_combined_load_series_6_5_5_w,
    summarize_hourly_energy_need_postprocessing_6_5_4_2_6_5_15,
    write_hourly_energy_need_postprocessing_report_files,
)


def test_load_hourly_energy_need_postprocessing_metadata():
    metadata = load_hourly_energy_need_postprocessing_metadata()
    assert metadata["package_version"].startswith("v0.60")
    assert metadata["clause"] == "6.5.4.2 and 6.5.15"


def test_split_signed_combined_load_series_6_5_5_w():
    result = split_signed_combined_load_series_6_5_5_w([100.0, -50.0, 0.0])
    assert result["heating_load_series_w"] == [100.0, 0.0, 0.0]
    assert result["cooling_load_series_w"] == [0.0, 50.0, 0.0]


def test_hourly_load_series_to_energy_series_6_5_4_2_kwh():
    assert hourly_load_series_to_energy_series_6_5_4_2_kwh([1000.0, 500.0], 1.0) == [1.0, 0.5]
    assert hourly_load_series_to_energy_series_6_5_4_2_kwh([1000.0], 0.5) == [0.5]


def test_hourly_load_series_to_energy_series_rejects_negative_load():
    with pytest.raises(ValueError, match="greater than or equal to zero"):
        hourly_load_series_to_energy_series_6_5_4_2_kwh([-1.0], 1.0)


def test_aggregate_hourly_energy_needs_by_month_6_5_4_2():
    result = aggregate_hourly_energy_needs_by_month_6_5_4_2(
        heating_load_series_w=[1000.0, 2000.0, 0.0],
        cooling_load_series_w=[0.0, 0.0, 500.0],
        month_index_series=[1, 1, 2],
        time_interval_h=1.0,
    )
    assert result["annual_sensible_heating_energy_need_kwh"] == 3.0
    assert result["annual_sensible_cooling_energy_need_kwh"] == 0.5
    assert result["monthly_energy_needs"][0]["sensible_heating_energy_need_kwh"] == 3.0
    assert result["monthly_energy_needs"][1]["sensible_cooling_energy_need_kwh"] == 0.5


def test_aggregate_hourly_energy_needs_rejects_month_length_mismatch():
    with pytest.raises(ValueError, match="length must match"):
        aggregate_hourly_energy_needs_by_month_6_5_4_2([1.0], [0.0], [1, 2], 1.0)


def test_aggregate_hourly_energy_needs_rejects_invalid_month():
    with pytest.raises(ValueError, match="between 1 and 12"):
        aggregate_hourly_energy_needs_by_month_6_5_4_2([1.0], [0.0], [13], 1.0)


def test_summarize_hourly_energy_need_postprocessing_from_signed_series():
    result = summarize_hourly_energy_need_postprocessing_6_5_4_2_6_5_15(
        {
            "signed_combined_load_series_w": [1000.0, -500.0, 0.0],
            "month_index_series": [1, 1, 2],
            "time_interval_h": 1.0,
        }
    )
    assert result["annual_sensible_heating_energy_need_kwh"] == 1.0
    assert result["annual_sensible_cooling_energy_need_kwh"] == 0.5
    assert result["annual_monthly_energy_need_postprocessing_complete"] is True
    assert result["clause_7_2_verified"] is False


def test_summarize_hourly_energy_need_postprocessing_from_load_control_summary():
    result = summarize_hourly_energy_need_postprocessing_6_5_4_2_6_5_15(
        {
            "hourly_load_control_summary": {
                "heating_load_series_w": [0.0, 1000.0],
                "cooling_load_series_w": [250.0, 0.0],
            },
            "month_index_series": [3, 3],
            "time_interval_h": 1.0,
        }
    )
    assert result["source"] == "hourly_load_control_summary"
    assert result["monthly_energy_needs"][0]["month"] == 3
    assert result["monthly_energy_needs"][0]["sensible_heating_energy_need_kwh"] == 1.0
    assert result["monthly_energy_needs"][0]["sensible_cooling_energy_need_kwh"] == 0.25


def test_write_hourly_energy_need_postprocessing_report_files(tmp_path: Path):
    summary = summarize_hourly_energy_need_postprocessing_6_5_4_2_6_5_15(
        {
            "signed_combined_load_series_w": [1000.0, -500.0],
            "month_index_series": [1, 1],
            "time_interval_h": 1.0,
        }
    )
    paths = write_hourly_energy_need_postprocessing_report_files(summary, tmp_path, "case")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    loaded = json.loads(Path(paths["json"]).read_text(encoding="utf-8"))
    assert loaded["status"] == "hourly_energy_need_postprocessing_complete_without_clause_7_2_verification"
