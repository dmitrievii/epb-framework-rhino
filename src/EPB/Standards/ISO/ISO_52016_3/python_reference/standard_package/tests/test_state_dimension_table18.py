from standard_core.annex_c import get_annex_c_state_position
from standard_core.state_dimensions import (
    build_unique_state_id_from_dimensions,
    describe_annex_c_state_position_dimensions,
    get_annex_c_state_extension_mapping,
    get_shading_state_dimension,
    list_shading_state_dimensions,
    load_state_dimension_records,
    validate_shading_state_registry,
)


def test_load_state_dimension_records():
    rows = load_state_dimension_records("shading_state_dimensions.csv")
    assert len(rows) == 4
    assert rows[0]["audit_id"] == "ISO52016-3-TBL-018"


def test_list_and_get_table18_dimensions():
    dimension_ids = {row["dimension_id"] for row in list_shading_state_dimensions()}
    assert {"primary", "secondary_option_1", "secondary_option_2", "tertiary"}.issubset(dimension_ids)
    secondary = get_shading_state_dimension("secondary_option_1")
    assert secondary["combination_role"] == "optional_property_dimension"
    assert "Slat position" in secondary["examples"]


def test_build_unique_state_id_from_dimensions():
    assert build_unique_state_id_from_dimensions("fully_extended", "slats_half_open") == "primary=fully_extended|secondary_option_1=slats_half_open"
    assert build_unique_state_id_from_dimensions("retracted") == "primary=retracted"


def test_build_unique_state_id_rejects_empty_primary():
    try:
        build_unique_state_id_from_dimensions(" ")
    except ValueError as exc:
        assert "primary_state_id" in str(exc)
    else:
        raise AssertionError("Expected empty primary_state_id to fail")


def test_validate_shading_state_registry():
    result = validate_shading_state_registry([
        {"primary_state_id": "retracted"},
        {"primary_state_id": "fully_extended", "secondary_option_1_state_id": "slats_open"},
    ])
    assert result["is_valid"] is True
    assert result["combined_state_ids"] == [
        "primary=retracted",
        "primary=fully_extended|secondary_option_1=slats_open",
    ]


def test_validate_shading_state_registry_detects_duplicate():
    result = validate_shading_state_registry([
        {"primary_state_id": "retracted"},
        {"primary_state_id": "retracted"},
    ])
    assert result["is_valid"] is False
    assert "duplicate" in result["errors"][0]


def test_annex_c_state_extension_mapping():
    mapping = get_annex_c_state_extension_mapping("external_or_integrated_venetian", 2)
    assert mapping["table18_dimension_id"] == "secondary_option_1"
    assert mapping["extension_description"] == "slats half open"
    assert mapping["slat_angle_deg"] == "45"


def test_describe_annex_c_state_position_dimensions():
    state_row = get_annex_c_state_position(
        table_number="Table C.3",
        control_mode="automated",
        state_number=6,
    )
    enriched = describe_annex_c_state_position_dimensions(
        state_row,
        element_family="external_or_integrated_venetian",
    )
    assert enriched["state_dimension_metadata"]["table18_dimension_id"] == "secondary_option_1"
    assert enriched["state_dimension_metadata"]["slat_angle_deg"] == "45"
