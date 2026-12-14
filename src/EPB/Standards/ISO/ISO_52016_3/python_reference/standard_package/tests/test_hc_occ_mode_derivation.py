from pathlib import Path
import json

import pytest

from run_case import run_case
from standard_core.control_modes import (
    hc_mode_from_previous_day_needs,
    hc_mode_from_previous_day_outdoor_temperature,
    occ_mode_from_schedule,
)

ROOT = Path(__file__).resolve().parents[1]


def test_hc_mode_from_previous_day_needs_load_and_temperature_signals():
    assert hc_mode_from_previous_day_needs(5.0, 1.0, 21.0) == "HE"
    assert hc_mode_from_previous_day_needs(1.0, 4.0, 22.0) == "CO"
    assert hc_mode_from_previous_day_needs(0.0, 0.0, 19.9) == "HE"
    assert hc_mode_from_previous_day_needs(0.0, 0.0, 23.1) == "CO"
    assert hc_mode_from_previous_day_needs(0.0, 0.0, 20.0) == "NE"
    assert hc_mode_from_previous_day_needs(0.0, 0.0, 23.0) == "NE"


def test_hc_mode_from_previous_day_needs_rejects_invalid_and_conflicting_inputs():
    with pytest.raises(ValueError):
        hc_mode_from_previous_day_needs(-1.0, 0.0, 21.0)
    with pytest.raises(ValueError):
        hc_mode_from_previous_day_needs(1.0, 0.0, 21.0, 23.0, 20.0)
    with pytest.raises(ValueError):
        hc_mode_from_previous_day_needs(5.0, 1.0, 24.0)


def test_hc_mode_from_previous_day_outdoor_temperature_boundaries():
    assert hc_mode_from_previous_day_outdoor_temperature(11.999) == "HE"
    assert hc_mode_from_previous_day_outdoor_temperature(12.0) == "NE"
    assert hc_mode_from_previous_day_outdoor_temperature(14.0) == "NE"
    assert hc_mode_from_previous_day_outdoor_temperature(16.0) == "NE"
    assert hc_mode_from_previous_day_outdoor_temperature(16.001) == "CO"
    with pytest.raises(ValueError):
        hc_mode_from_previous_day_outdoor_temperature(14.0, 16.0, 12.0)


def test_occ_mode_from_schedule_mapping_and_conflict():
    assert occ_mode_from_schedule(True, False, False) == "OCC-AW"
    assert occ_mode_from_schedule(False, True, False) == "OCC-SLP"
    assert occ_mode_from_schedule(False, False, False) == "UNOCC"
    assert occ_mode_from_schedule(True, False, True) == "UNOCC"
    with pytest.raises(ValueError):
        occ_mode_from_schedule(True, True, False)


def test_run_case_uses_derived_hc_and_occupancy_modes(tmp_path):
    case = {
        "case_id": "test_reference_control_state_derivation",
        "standard": "ISO 52016-3",
        "calculation_mode": "reference_control_state_demo",
        "time_step_h": 1,
        "adaptive_element": {"element_id": "w1", "area_m2": 1.0},
        "reference_control_state": {
            "derive_hc_mode_from_previous_day_needs": {
                "previous_day_heating_need_kwh": 1.0,
                "previous_day_cooling_need_kwh": 4.0,
                "previous_day_operative_temperature_c": 22.5
            },
            "derive_occ_mode_from_schedule": {
                "occupied_awake": True,
                "occupied_sleeping": False,
                "fixed_absence": False
            },
            "state_selection": {
                "element_family": "external_or_integrated_roller_or_chromogenic",
                "space_category": "residential",
                "control_mode": "automated",
                "day_mode": "DA",
                "hc_mode": "NE",
                "tint_mode": "TV",
                "rad_mode": "RH",
                "glare_mode": "GN",
                "daylight_mode": "LL",
                "occupancy_mode": "UNOCC",
                "use_derived_hc_mode": True,
                "use_derived_occupancy_mode": True
            }
        }
    }
    path = tmp_path / "case.json"
    path.write_text(json.dumps(case), encoding="utf-8")
    result = run_case(path)
    outputs = result["outputs"]
    assert outputs["derived_hc_mode_from_previous_day_needs"] == "CO"
    assert outputs["derived_occupancy_mode"] == "OCC-AW"
    state = outputs["reference_control_state"]
    assert state["modes_used"]["hc_mode"] == "CO"
    assert state["occupancy_mode"] == "OCC-AW"
    assert state["state_number"] == 18
