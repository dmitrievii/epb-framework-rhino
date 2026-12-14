import pytest

from iso13790.annex_f import (
    AnnexFValueError,
    HourlyClimateRecord,
    YEAR_PERIOD,
    month_period,
    period_length_from_days,
    month_hour_slices,
    monthly_means_from_hourly,
    monthly_mean_climate_from_hourly_records,
    validate_hourly_climate_records,
    validate_representative_weather_file_metadata,
    run_annex_f_self_checks,
)


def test_table_f1_month_and_year_lengths():
    assert month_period(1).hours == 744
    assert month_period(2).megaseconds == pytest.approx(2.4192)
    assert month_period(4).megaseconds == pytest.approx(2.5920)
    assert YEAR_PERIOD.hours == 8760
    with pytest.raises(AnnexFValueError):
        month_period(13)


def test_season_period_length_from_days():
    season = period_length_from_days(25.5)
    assert season.hours == pytest.approx(612.0)
    assert season.megaseconds == pytest.approx(2.2032)
    with pytest.raises(AnnexFValueError):
        period_length_from_days(-1)


def test_month_hour_slices_sum_to_year():
    slices = month_hour_slices()
    assert slices[1] == slice(0, 744)
    assert slices[2] == slice(744, 1416)
    assert slices[12].stop == 8760


def test_monthly_means_from_hourly():
    values = [1.0] * 744 + [2.0] * (8760 - 744)
    monthly = monthly_means_from_hourly(values)
    assert monthly[1] == pytest.approx(1.0)
    assert monthly[2] == pytest.approx(2.0)
    with pytest.raises(AnnexFValueError):
        monthly_means_from_hourly([1.0])


def _records():
    return [
        HourlyClimateRecord(
            dry_bulb_air_temperature_deg_c=float(i % 24),
            solar_irradiance_by_plane_w_m2={"south_90": 100.0, "east_90": 50.0},
            solar_height_deg=30.0,
            solar_azimuth_deg=180.0,
            day_of_week=(i // 24) % 7 + 1,
            wind_speed_m_s=3.0,
            wind_direction_deg=180.0,
            albedo=0.2,
            relative_humidity_percent=50.0,
        )
        for i in range(8760)
    ]


def test_validate_hourly_records_and_monthly_climate_aggregation():
    records = _records()
    validate_hourly_climate_records(records, require_optional_relevant_data=True)
    monthly = monthly_mean_climate_from_hourly_records(records)
    assert monthly["monthly_mean_incident_solar_radiation_by_plane_w_m2"]["south_90"][1] == pytest.approx(100.0)
    assert monthly["monthly_mean_incident_solar_radiation_by_plane_w_m2"]["east_90"][1] == pytest.approx(50.0)


def test_validate_hourly_records_rejects_missing_required_data():
    records = _records()
    bad = list(records)
    bad[0] = HourlyClimateRecord(
        dry_bulb_air_temperature_deg_c=0.0,
        solar_irradiance_by_plane_w_m2={"south_90": 100.0},
        solar_height_deg=None,
        solar_azimuth_deg=180.0,
        day_of_week=1,
    )
    with pytest.raises(AnnexFValueError):
        validate_hourly_climate_records(bad)


def test_validate_hourly_records_rejects_inconsistent_planes():
    records = _records()
    bad = list(records)
    bad[5] = HourlyClimateRecord(
        dry_bulb_air_temperature_deg_c=5.0,
        solar_irradiance_by_plane_w_m2={"west_90": 100.0},
        solar_height_deg=30.0,
        solar_azimuth_deg=180.0,
        day_of_week=1,
    )
    with pytest.raises(AnnexFValueError):
        monthly_mean_climate_from_hourly_records(bad)


def test_validate_representative_weather_file_metadata():
    validate_representative_weather_file_metadata({
        "latitude_deg": 48.2,
        "longitude_deg": 16.4,
        "altitude_m": 200.0,
        "day_of_week_of_january_1": 1,
    })
    with pytest.raises(AnnexFValueError):
        validate_representative_weather_file_metadata({"latitude_deg": 99.0})


def test_annex_f_self_checks():
    report = run_annex_f_self_checks()
    assert report["all_checks_pass"]
    assert report["implemented_annex_f_equation_count"] == 0
    assert report["implemented_annex_f_table_count"] == 1
