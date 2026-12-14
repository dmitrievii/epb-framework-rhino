import pytest

from standard_core.ventilated_cavity import (
    list_avf_default_rules,
    lookup_avf_default_rule,
    select_avf_mode_from_table34,
)


def test_list_avf_default_rules_loads_table34_data():
    rows = list_avf_default_rules()
    assert len(rows) == 8
    assert {row["audit_id"] for row in rows} == {"ISO52016-3-TBL-034"}
    assert rows[0]["source_table"] == "Table 34"


def test_lookup_avf_default_rule_day_heating_high_radiation():
    rule = lookup_avf_default_rule(day_mode="DA", hc_mode="HE", rad_mode="RH")
    assert rule["rule_id"] == "T34-DA-HE-RH"
    assert rule["main_function"] == "harvest_solar_heat"
    assert rule["candidate_avf_modes"] == ["AVF-EI", "AVF-II"]


def test_lookup_avf_default_rule_requires_heat_flow_when_needed():
    with pytest.raises(ValueError):
        lookup_avf_default_rule(day_mode="DA", hc_mode="CO", rad_mode="RL")
    outward = lookup_avf_default_rule(day_mode="DA", hc_mode="CO", rad_mode="RL", heat_flow_mode="HFLOUT")
    inward = lookup_avf_default_rule(day_mode="DA", hc_mode="CO", rad_mode="RL", heat_flow_mode="HFLIN")
    assert outward["main_function"] == "cool_down_cavity"
    assert inward["main_function"] == "cool_down_internal_surface"


def test_lookup_avf_default_rule_night_heating_ignores_radiation():
    rule = lookup_avf_default_rule(day_mode="NI", hc_mode="HE")
    assert rule["rule_id"] == "T34-NI-HE"
    assert rule["candidate_avf_modes"] == ["AVF-IE", "AVF-II"]


def test_lookup_avf_default_rule_rejects_neutral_mode():
    with pytest.raises(ValueError):
        lookup_avf_default_rule(day_mode="DA", hc_mode="NE", rad_mode="RL")


def test_select_avf_mode_requires_explicit_preference_for_final_mode():
    unresolved = select_avf_mode_from_table34(day_mode="DA", hc_mode="CO", rad_mode="RH")
    assert unresolved["selected_avf_mode"] is None
    assert unresolved["selection_status"] == "requires_explicit_preferred_avf_mode_from_iso52016_1_air_path_context"
    selected = select_avf_mode_from_table34(day_mode="DA", hc_mode="CO", rad_mode="RH", preferred_avf_mode="AVF-EE")
    assert selected["selected_avf_mode"] == "AVF-EE"
    assert selected["selection_status"] == "selected_from_explicit_preferred_avf_mode"


def test_select_avf_mode_rejects_non_candidate_mode():
    with pytest.raises(ValueError):
        select_avf_mode_from_table34(day_mode="DA", hc_mode="HE", rad_mode="RL", preferred_avf_mode="AVF-EE")
