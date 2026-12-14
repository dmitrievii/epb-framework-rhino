import pytest

from standard_core.control_modes import (
    day_mode_from_fixed_hours,
    day_mode_from_irradiance_threshold,
    day_mode_from_solar_height,
    day_mode_from_sunrise_sunset,
    daylight_mode_from_internal_desk_illuminance,
    glare_mode_from_external_illuminance,
    rad_mode_from_annex_c_illuminance,
    rad_mode_from_annex_c_irradiance,
)


def test_day_mode_methods():
    assert day_mode_from_solar_height(0.1) == "DA"
    assert day_mode_from_solar_height(0.0) == "NI"
    assert day_mode_from_sunrise_sunset(12.0, 6.0, 18.0) == "DA"
    assert day_mode_from_sunrise_sunset(18.0, 6.0, 18.0) == "NI"
    assert day_mode_from_fixed_hours(8.0, 7.0, 19.0) == "DA"
    assert day_mode_from_fixed_hours(6.0, 7.0, 19.0) == "NI"
    assert day_mode_from_irradiance_threshold(2.0, 1.0) == "DA"
    assert day_mode_from_irradiance_threshold(1.0, 1.0) == "NI"
    with pytest.raises(ValueError):
        day_mode_from_sunrise_sunset(12.0, 18.0, 6.0)
    with pytest.raises(ValueError):
        day_mode_from_irradiance_threshold(-1.0, 1.0)


def test_rad_mode_from_annex_c_illuminance_and_irradiance():
    assert rad_mode_from_annex_c_illuminance("ExVen-AUT-OFF", "CO", "TV", 9000.0) == "RL"
    assert rad_mode_from_annex_c_illuminance("ExVen-AUT-OFF", "CO", "TV", 16000.0) == "RH"
    assert rad_mode_from_annex_c_illuminance("ExVen-AUT-OFF", "CO", "TV", 12000.0) == "NO_CHANGE"
    assert rad_mode_from_annex_c_illuminance("ExVen-AUT-OFF", "CO", "TV", 12000.0, "RH") == "RH"
    assert rad_mode_from_annex_c_illuminance("ExVen-AUT-OFF", "HE", "TN", 16000.0) == "RX"
    assert rad_mode_from_annex_c_irradiance("ExVen-AUT-OFF", "CO", "TV", 140.0) == "RH"
    with pytest.raises(ValueError):
        rad_mode_from_annex_c_illuminance("ExVen-AUT-OFF", "BAD", "TV", 16000.0)
    with pytest.raises(ValueError):
        rad_mode_from_annex_c_illuminance("ExVen-AUT-OFF", "CO", "TV", -1.0)


def test_glare_mode_from_external_illuminance():
    assert glare_mode_from_external_illuminance(0.0) == "GN"
    assert glare_mode_from_external_illuminance(100000.0) == "GY"
    # Equality at the limit is not exceedance.
    threshold_lx = (0.45 - 0.184) / (0.25 * 6.22e-5)
    assert glare_mode_from_external_illuminance(threshold_lx) == "GN"
    with pytest.raises(ValueError):
        glare_mode_from_external_illuminance(1000.0, -0.1)


def test_daylight_mode_from_formula_4():
    assert daylight_mode_from_internal_desk_illuminance(
        external_illuminance_lx=1000.0,
        daylight_transmittance_tau_v=0.1,
        height_above_1m_m=1.0,
        a_dayl_1_m=1.0,
        b_dayl_lx=0.0,
    ) == "LL"
    assert daylight_mode_from_internal_desk_illuminance(
        external_illuminance_lx=10000.0,
        daylight_transmittance_tau_v=0.5,
        height_above_1m_m=1.0,
        a_dayl_1_m=1.0,
        b_dayl_lx=0.0,
    ) == "LN"
    # Equality at the Table 33 limit is not low daylight.
    assert daylight_mode_from_internal_desk_illuminance(300.0, 1.0, 1.0, 1.0, 0.0) == "LN"
    with pytest.raises(ValueError):
        daylight_mode_from_internal_desk_illuminance(1000.0, 0.1, 1.0, 1.0, 0.0, -1.0)
