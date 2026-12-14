import pytest

from standard_core.ventilated_cavity import (
    build_combined_state_id_with_ventilation,
    define_ventilation_state,
    validate_ventilation_state_registry,
)


def test_define_mechanical_ventilation_state():
    state = define_ventilation_state(
        state_number=1,
        description="mechanical exhaust via cavity",
        ventilation_type_identifier="AVF_MECH",
        ventilation_mode_identifier="AVF-IE",
        mechanical_air_flow_rate_m3_s=0.025,
    )
    assert state["ventilation_state_id"] == "vest_001_AVF_MECH_AVF_IE"
    assert state["ventilation_mode_identifier"] == "AVF_IE"
    assert state["ventilation_mode_identifier_table34_alias"] == "AVF-IE"
    assert state["air_flow_direction"] == "internal_to_external"
    assert state["mechanical_air_flow_rate_m3_s"] == 0.025
    assert state["airflow_status"] == "mechanical_air_flow_rate_specified"


def test_define_mechanical_ventilation_state_requires_airflow():
    with pytest.raises(ValueError, match="AVF_MECH states require"):
        define_ventilation_state(
            state_number=1,
            description="mechanical supply without flow",
            ventilation_type_identifier="AVF_MECH",
            ventilation_mode_identifier="AVF_EI",
        )


def test_define_natural_ventilation_state_requires_opening_metadata():
    with pytest.raises(ValueError, match="AVF_NAT states require"):
        define_ventilation_state(
            state_number=1,
            description="natural state without openings",
            ventilation_type_identifier="AVF_NAT",
            ventilation_mode_identifier="AVF_EE",
        )
    state = define_ventilation_state(
        state_number=2,
        description="natural external circulation",
        ventilation_type_identifier="AVF_NAT",
        ventilation_mode_identifier="AVF_EE",
        inner_opening_area_m2=0.04,
        outer_opening_area_m2=0.05,
    )
    assert state["air_flow_direction"] == "external_to_external"
    assert state["airflow_status"] == "natural_air_flow_rate_external_reference_required_iso15099_or_m2_8"


def test_define_hybrid_state_requires_mechanical_and_natural_components():
    with pytest.raises(ValueError, match="mechanical component"):
        define_ventilation_state(
            state_number=3,
            description="hybrid missing mechanical",
            ventilation_type_identifier="AVF_HYB",
            ventilation_mode_identifier="AVF_EI",
            natural_opening_description="inner and outer vents half open",
        )
    with pytest.raises(ValueError, match="natural component"):
        define_ventilation_state(
            state_number=3,
            description="hybrid missing openings",
            ventilation_type_identifier="AVF_HYB",
            ventilation_mode_identifier="AVF_EI",
            mechanical_air_flow_rate_m3_s=0.015,
        )
    state = define_ventilation_state(
        state_number=3,
        description="hybrid supply state",
        ventilation_type_identifier="AVF_HYB",
        ventilation_mode_identifier="AVF_EI",
        mechanical_air_flow_rate_m3_s=0.015,
        natural_opening_description="inner and outer vents half open",
    )
    assert state["airflow_status"] == "hybrid_state_partly_specified_natural_component_external_reference_required"


def test_define_buffer_state_rejects_positive_flow():
    with pytest.raises(ValueError, match="AVF_BUF"):
        define_ventilation_state(
            state_number=4,
            description="invalid buffer with flow",
            ventilation_type_identifier="AVF_MECH",
            ventilation_mode_identifier="AVF_BUF",
            mechanical_air_flow_rate_m3_s=0.01,
        )
    state = define_ventilation_state(
        state_number=4,
        description="buffer state",
        ventilation_type_identifier="AVF_NAT",
        ventilation_mode_identifier="AVF_BUF",
        inner_opening_area_m2=0.0,
        outer_opening_area_m2=0.0,
    )
    assert state["airflow_status"] == "buffer_mode_no_cavity_ventilation"
    assert state["ventilation_mode_identifier_table34_alias"] is None


def test_validate_ventilation_state_registry():
    state_1 = define_ventilation_state(
        1,
        "mechanical exhaust",
        "AVF_MECH",
        "AVF_IE",
        mechanical_air_flow_rate_m3_s=0.02,
    )
    state_2 = define_ventilation_state(
        2,
        "natural external circulation",
        "AVF_NAT",
        "AVF_EE",
        natural_opening_description="outer and inner vents open",
    )
    summary = validate_ventilation_state_registry([state_1, state_2], expected_number_of_ventilation_states=2)
    assert summary["number_of_ventilation_states"] == 2
    assert summary["status"] == "valid_ventilation_state_registry"
    assert summary["has_external_reference_required_airflow_components"] is True
    assert summary["external_reference_required_state_ids"] == [state_2["ventilation_state_id"]]


def test_validate_ventilation_state_registry_rejects_duplicates():
    state = define_ventilation_state(
        1,
        "mechanical exhaust",
        "AVF_MECH",
        "AVF_IE",
        mechanical_air_flow_rate_m3_s=0.02,
    )
    with pytest.raises(ValueError, match="ventilation_state_id values must be unique"):
        validate_ventilation_state_registry([state, dict(state)])


def test_validate_ventilation_state_registry_rejects_expected_nvest_mismatch():
    state = define_ventilation_state(
        1,
        "mechanical exhaust",
        "AVF_MECH",
        "AVF_IE",
        mechanical_air_flow_rate_m3_s=0.02,
    )
    with pytest.raises(ValueError, match="does not match"):
        validate_ventilation_state_registry([state], expected_number_of_ventilation_states=2)


def test_build_combined_state_id_with_ventilation():
    combined = build_combined_state_id_with_ventilation(
        "st_primary_extended_secondary_open",
        "vest_001_AVF_MECH_AVF_IE",
    )
    assert combined == "st_primary_extended_secondary_open__vest_001_AVF_MECH_AVF_IE"
    with pytest.raises(ValueError, match="beginning with 'vest_'"):
        build_combined_state_id_with_ventilation("st_1", "bad")
