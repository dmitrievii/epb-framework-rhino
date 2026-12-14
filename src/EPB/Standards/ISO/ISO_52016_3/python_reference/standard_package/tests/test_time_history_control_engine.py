import pytest

from standard_core.time_history import (
    run_reference_control_time_history,
    summarize_reference_control_time_history,
)


def test_manual_unoccupied_and_sleeping_persist_previous_state():
    sequence = [
        {"day_mode": "DA", "hc_mode": "CO", "tint_mode": "TV", "rad_mode": "RH", "glare_mode": "GN", "daylight_mode": "LN", "occupancy_mode": "OCC-AW"},
        {"day_mode": "DA", "hc_mode": "HE", "tint_mode": "TN", "rad_mode": "RL", "glare_mode": "GN", "daylight_mode": "LN", "occupancy_mode": "UNOCC"},
        {"day_mode": "NI", "hc_mode": "HE", "tint_mode": "TN", "rad_mode": "RL", "glare_mode": "GN", "daylight_mode": "LN", "occupancy_mode": "OCC-SLP"},
    ]
    result = run_reference_control_time_history(
        element_family="external_or_integrated_roller_or_chromogenic",
        space_category="residential",
        control_mode="manual",
        hourly_control_modes=sequence,
    )
    assert result[0]["state_number"] == 17
    assert result[1]["state_number"] == 17
    assert result[2]["state_number"] == 17
    assert result[1]["previous_state_number_used"] == 17
    assert result[2]["state_persisted_from_previous_hour"] is True


def test_manual_unoccupied_first_record_requires_initial_state():
    sequence = [
        {"day_mode": "DA", "hc_mode": "HE", "tint_mode": "TN", "rad_mode": "RL", "glare_mode": "GN", "daylight_mode": "LN", "occupancy_mode": "UNOCC"},
    ]
    with pytest.raises(ValueError):
        run_reference_control_time_history(
            element_family="external_or_integrated_roller_or_chromogenic",
            space_category="residential",
            control_mode="manual",
            hourly_control_modes=sequence,
        )
    result = run_reference_control_time_history(
        element_family="external_or_integrated_roller_or_chromogenic",
        space_category="residential",
        control_mode="manual",
        hourly_control_modes=sequence,
        initial_previous_state_number=6,
    )
    assert result[0]["state_number"] == 6
    assert result[0]["selection_rule"] == "manual_same_position_as_last_occupied_hour"


def test_automated_residential_unoccupied_uses_same_state_without_correction():
    sequence = [
        {"day_mode": "DA", "hc_mode": "CO", "tint_mode": "TV", "rad_mode": "RH", "glare_mode": "GY", "daylight_mode": "LL", "occupancy_mode": "OCC-AW"},
        {"day_mode": "DA", "hc_mode": "CO", "tint_mode": "TV", "rad_mode": "RH", "glare_mode": "GY", "daylight_mode": "LL", "occupancy_mode": "UNOCC"},
    ]
    result = run_reference_control_time_history(
        element_family="external_or_integrated_roller_or_chromogenic",
        space_category="residential",
        control_mode="automated",
        hourly_control_modes=sequence,
    )
    assert result[0]["state_number"] == 18
    assert result[1]["state_number"] == 18
    assert result[0]["corrected_extended_fraction"] == pytest.approx(0.8)
    assert result[1]["corrected_extended_fraction"] == pytest.approx(1.0)
    assert result[1]["selection"]["occupant_correction_applied"] is False


def test_automated_office_unoccupied_suppresses_glare_daylight_correction():
    sequence = [
        {"day_mode": "DA", "hc_mode": "CO", "tint_mode": "TV", "rad_mode": "RH", "glare_mode": "GY", "daylight_mode": "LL", "occupancy_mode": "UNOCC"},
    ]
    result = run_reference_control_time_history(
        element_family="external_or_integrated_venetian",
        space_category="office",
        control_mode="automated",
        hourly_control_modes=sequence,
    )
    assert result[0]["state_number"] == 17
    assert result[0]["selection"]["modes_used"]["glare_mode"] == "GN"
    assert result[0]["selection"]["modes_used"]["daylight_mode"] == "LN"
    assert result[0]["selection"]["occupant_correction_applied"] is False


def test_state_history_summary_counts_states():
    rows = [
        {"state_number": 17, "selection_rule": "a", "corrected_extended_fraction": 0.8},
        {"state_number": 17, "selection_rule": "a", "corrected_extended_fraction": 1.0},
        {"state_number": 18, "selection_rule": "b", "corrected_extended_fraction": 0.6},
    ]
    summary = summarize_reference_control_time_history(rows)
    assert summary["total_hours"] == 3
    assert summary["state_number_counts_h"] == {"17": 2, "18": 1}
    assert summary["selection_rule_counts_h"] == {"a": 2, "b": 1}
    assert summary["mean_corrected_extended_fraction"] == pytest.approx(0.8)
