import pytest

from standard_core.control_modes import (
    heat_flow_direction_simplified,
    rad_mode_with_hysteresis,
    tint_mode_from_operative_temperature,
)
from standard_core.reference_scenarios import (
    lookup_reference_control_state,
    qualitative_state_from_table_32,
    state_identifier_matches_modes,
)
from standard_core.user_behaviour import apply_user_behaviour_approach_1


def test_tint_mode_from_operative_temperature_boundaries():
    assert tint_mode_from_operative_temperature(21.999) == "TN"
    assert tint_mode_from_operative_temperature(22.0) == "TH"
    assert tint_mode_from_operative_temperature(23.999) == "TH"
    assert tint_mode_from_operative_temperature(24.0) == "TV"
    with pytest.raises(ValueError):
        tint_mode_from_operative_temperature(22.0, 24.0, 22.0)


def test_rad_mode_with_hysteresis_deadband_and_boundaries():
    assert rad_mode_with_hysteresis(1000.0, 2000.0, 4000.0) == "RL"
    assert rad_mode_with_hysteresis(5000.0, 2000.0, 4000.0) == "RH"
    assert rad_mode_with_hysteresis(3000.0, 2000.0, 4000.0, "RH") == "RH"
    assert rad_mode_with_hysteresis(2000.0, 2000.0, 4000.0, "RL") == "RL"
    assert rad_mode_with_hysteresis(3000.0, 2000.0, 4000.0) == "NO_CHANGE"
    with pytest.raises(ValueError):
        rad_mode_with_hysteresis(1.0, 3.0, 2.0)
    with pytest.raises(ValueError):
        rad_mode_with_hysteresis(1.0, 2.0, 3.0, "NO_CHANGE")


def test_heat_flow_direction_simplified():
    assert heat_flow_direction_simplified(22.0, 10.0) == "HFLOUT"
    assert heat_flow_direction_simplified(10.0, 22.0) == "HFLIN"
    assert heat_flow_direction_simplified(20.0, 20.0) == "HFLIN"


def test_apply_user_behaviour_approach_1():
    assert apply_user_behaviour_approach_1(1.0, -0.2) == pytest.approx(0.8)
    assert apply_user_behaviour_approach_1(1.0, -0.2, apply_correction=False) == pytest.approx(1.0)
    assert apply_user_behaviour_approach_1(-0.4, -0.4) == pytest.approx(-0.8)


def test_qualitative_state_from_table_32():
    assert qualitative_state_from_table_32("HE", "TN", "RL", "GN", "LN")["qualitative_state"] == "lightest"
    assert qualitative_state_from_table_32("HE", "TN", "RL", "GY", "LN")["qualitative_state"] == "darkest"
    assert qualitative_state_from_table_32("CO", "TV", "RH", "GX", "LL")["qualitative_state"] == "dark_or_darkest"
    assert qualitative_state_from_table_32("NE", "TH", "RL", "GN", "LN")["qualitative_state"] == "lightest"
    with pytest.raises(ValueError):
        qualitative_state_from_table_32("BAD", "TV", "RH", "GX", "LL")


def test_state_identifier_matches_modes_with_wildcards():
    assert state_identifier_matches_modes("DA-CO-TV-RH-GX-LL", "DA", "CO", "TV", "RH", "GY", "LL")
    assert state_identifier_matches_modes("DA-HE-TX-RX-GN-LX", "DA", "HE", "TV", "RL", "GN", "LL")
    assert state_identifier_matches_modes("NI-NE-Tx-RX-GX-LX", "NI", "NE", "TN", "RH", "GY", "LL")
    assert not state_identifier_matches_modes("NI-NE-Tx-RX-GX-LX", "NI", "NE", "TV", "RL", "GN", "LN")
    with pytest.raises(ValueError):
        state_identifier_matches_modes("DA-CO-TV", "DA", "CO", "TV", "RH", "GN", "LL")


def test_lookup_reference_control_state_daytime_occupied_awake():
    result = lookup_reference_control_state(
        element_family="external_or_integrated_venetian",
        space_category="office",
        control_mode="automated",
        day_mode="DA",
        hc_mode="CO",
        tint_mode="TV",
        rad_mode="RH",
        glare_mode="GN",
        daylight_mode="LL",
        occupancy_mode="OCC-AW",
    )
    assert result["table_number"] == "Table C.5"
    assert result["state_number"] == 18
    assert result["state_identifier"] == "DA-CO-TV-RH-GX-LL"
    assert result["corrected_extended_fraction"] == pytest.approx(0.8)
    assert result["state_extension_number_for_extended_part"] == 2
    assert result["qualitative_table_32"]["qualitative_state"] == "dark_or_darkest"


def test_lookup_reference_control_state_manual_unoccupied_requires_previous_state():
    with pytest.raises(ValueError):
        lookup_reference_control_state(
            element_family="external_or_integrated_roller_or_chromogenic",
            space_category="residential",
            control_mode="manual",
            day_mode="DA",
            hc_mode="CO",
            tint_mode="TV",
            rad_mode="RH",
            glare_mode="GN",
            daylight_mode="LL",
            occupancy_mode="UNOCC",
        )
    result = lookup_reference_control_state(
        element_family="external_or_integrated_roller_or_chromogenic",
        space_category="residential",
        control_mode="manual",
        day_mode="DA",
        hc_mode="CO",
        tint_mode="TV",
        rad_mode="RH",
        glare_mode="GN",
        daylight_mode="LL",
        occupancy_mode="UNOCC",
        previous_state_number=17,
    )
    assert result["selection_rule"] == "manual_same_position_as_last_occupied_hour"
    assert result["state_number"] == 17


def test_lookup_reference_control_state_automated_residential_without_correction():
    occupied = lookup_reference_control_state(
        element_family="external_or_integrated_roller_or_chromogenic",
        space_category="residential",
        control_mode="automated",
        day_mode="DA",
        hc_mode="CO",
        tint_mode="TV",
        rad_mode="RH",
        glare_mode="GY",
        daylight_mode="LL",
        occupancy_mode="OCC-AW",
    )
    unoccupied = lookup_reference_control_state(
        element_family="external_or_integrated_roller_or_chromogenic",
        space_category="residential",
        control_mode="automated",
        day_mode="DA",
        hc_mode="CO",
        tint_mode="TV",
        rad_mode="RH",
        glare_mode="GY",
        daylight_mode="LL",
        occupancy_mode="UNOCC",
    )
    assert occupied["state_number"] == unoccupied["state_number"] == 18
    assert occupied["corrected_extended_fraction"] == pytest.approx(0.8)
    assert unoccupied["corrected_extended_fraction"] == pytest.approx(1.0)
    assert not unoccupied["occupant_correction_applied"]
