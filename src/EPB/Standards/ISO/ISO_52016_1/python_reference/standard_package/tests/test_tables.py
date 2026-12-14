from __future__ import annotations

import csv
import math
from pathlib import Path

import pytest

from standard_core.tables import (
    air_density_at_altitude_kg_m3,
    get_assessed_object_general_data_fields,
    get_geometrical_input_fields,
    get_geometrical_output_fields,
    get_monthly_solar_declination_deg,
    get_table_b5_default_ventilation_contribution_factor,
    get_unconditioned_zone_choice_tables,
    get_physical_constant,
    get_spatial_temperature_averaging_choice_tables,
    get_table_b6_spatial_temperature_averaging_defaults,
    get_table_b7_default_thermal_coupling_selection,
    get_table_b8_default_thermal_coupling_properties,
    get_thermal_coupling_choice_tables,
    list_physical_constants,
)

ALLOWED = {
    "implemented",
    "implemented_as_data",
    "implemented_as_validation_reference",
    "no_code_informative",
    "no_code_explanatory",
    "external_reference_required",
    "not_yet_implemented",
}


def _rows(name: str):
    path = Path(__file__).resolve().parents[1] / "audit_inventory" / name
    with path.open("r", encoding="utf-8", newline="") as handle:
        return list(csv.DictReader(handle))


def test_table_inventory_exists_and_has_rows():
    rows = _rows("table_inventory.csv")
    assert len(rows) >= 80
    assert {"audit_id", "table_number", "table_title", "implementation_status"}.issubset(rows[0])


def test_table_inventory_statuses_are_allowed():
    rows = _rows("table_inventory.csv")
    assert all(row["implementation_status"] in ALLOWED for row in rows)


def test_constants_table_is_tracked_as_implemented_data():
    rows = _rows("table_inventory.csv")
    matches = [row for row in rows if row["audit_id"] == "ISO52016_TBL_20"]
    assert matches
    assert "Constants" in matches[0]["table_title"]
    assert matches[0]["implementation_status"] == "implemented_as_data"
    assert matches[0]["test_status"] == "tested"


def test_implemented_data_tables_are_tracked():
    rows = _rows("table_inventory.csv")
    by_id = {row["audit_id"]: row for row in rows}
    for audit_id in ["ISO52016_TBL_3", "ISO52016_TBL_11", "ISO52016_TBL_12", "ISO52016_TBL_A_4", "ISO52016_TBL_A_5", "ISO52016_TBL_A_6", "ISO52016_TBL_A_7", "ISO52016_TBL_A_8", "ISO52016_TBL_A_27", "ISO52016_TBL_A_28", "ISO52016_TBL_B_4", "ISO52016_TBL_B_5", "ISO52016_TBL_B_6", "ISO52016_TBL_B_7", "ISO52016_TBL_B_8", "ISO52016_TBL_B_27", "ISO52016_TBL_B_28"]:
        assert by_id[audit_id]["implementation_status"] == "implemented_as_data"
        assert by_id[audit_id]["test_status"] == "tested"


def test_table20_constants_existence():
    constants = list_physical_constants()
    assert {
        "atmospheric_pressure_pa",
        "specific_heat_air_j_kgk",
        "air_density_20c_sea_level_kg_m3",
        "latent_heat_vaporization_water_j_kg",
        "stefan_boltzmann_constant_w_m2k4",
    }.issubset(constants)


def test_table20_constants_lookup():
    assert get_physical_constant("atmospheric_pressure_pa").value == 101_325.0
    assert get_physical_constant("specific_heat_air_j_kgk").unit == "J/(kg*K)"
    with pytest.raises(KeyError):
        get_physical_constant("unknown_constant")


def test_table20_value_consistency():
    assert get_physical_constant("specific_heat_air_j_kgk").value == 1006.0
    assert get_physical_constant("air_density_20c_sea_level_kg_m3").value == 1.204
    assert get_physical_constant("latent_heat_vaporization_water_j_kg").value == 2_466_000.0
    assert math.isclose(get_physical_constant("stefan_boltzmann_constant_w_m2k4").value, 5.67e-8)


def test_monthly_solar_declination_lookup():
    assert get_monthly_solar_declination_deg(1) == -20.8
    assert get_monthly_solar_declination_deg("June") == 23.1
    with pytest.raises(ValueError):
        get_monthly_solar_declination_deg(13)


def test_air_density_altitude_zero_boundary():
    assert air_density_at_altitude_kg_m3(0.0) == pytest.approx(1.204)


def test_air_density_altitude_normal_value():
    expected = 1.204 * (1.0 - (0.00651 * 500.0) / 288.0) ** 4.255
    assert air_density_at_altitude_kg_m3(500.0) == pytest.approx(expected)


def test_air_density_altitude_unit_sign_convention():
    assert air_density_at_altitude_kg_m3(1000.0) < air_density_at_altitude_kg_m3(0.0)
    with pytest.raises(ValueError):
        air_density_at_altitude_kg_m3(-1.0)
    with pytest.raises(ValueError):
        air_density_at_altitude_kg_m3(0.0, sea_level_air_density_kg_m3=0.0)


def test_table11_general_data_fields():
    fields = get_assessed_object_general_data_fields()
    assert set(fields) == {
        "object_type",
        "building_category",
        "space_category",
        "application_type",
        "assessment_type",
        "calculation_case",
    }
    assert fields["object_type"].symbol == "EPB_OBJECT_TYPE"
    assert fields["calculation_case"].audit_id == "ISO52016_TBL_11"


def test_table12_geometrical_input_fields():
    fields = get_geometrical_input_fields()
    assert fields["useful_floor_area_per_elementary_space_m2"].symbol == "Ause;sp"
    assert fields["useful_floor_area_per_elementary_space_m2"].unit == "m2"
    assert fields["air_volume_per_elementary_space_m3"].symbol == "Vint;a;sp"
    assert fields["air_volume_per_elementary_space_m3"].unit == "m3"


def test_table3_geometrical_output_fields():
    fields = get_geometrical_output_fields()
    assert fields["useful_floor_area_per_thermal_zone_m2"].symbol == "Ause;zt"
    assert fields["air_volume_per_thermal_zone_m3"].symbol == "Vint;a;zt"


def test_unconditioned_zone_annex_choice_tables():
    tables = get_unconditioned_zone_choice_tables()
    assert "ISO52016_TBL_A_4" in tables
    assert "ISO52016_TBL_A_5" in tables
    assert "ISO52016_TBL_B_4" in tables
    assert "ISO52016_TBL_B_5" in tables
    assert tables["ISO52016_TBL_B_4"]["internal_zone_type_allowed"] is True
    assert tables["ISO52016_TBL_B_4"]["external_zone_default_b_values"] == "no default values provided"
    assert tables["ISO52016_TBL_B_5"]["ventilation_contribution_factor"] == pytest.approx(0.5)


def test_table_b5_default_ventilation_contribution_factor():
    assert get_table_b5_default_ventilation_contribution_factor() == pytest.approx(0.5)



def test_spatial_temperature_averaging_choice_tables():
    tables = get_spatial_temperature_averaging_choice_tables()
    assert "ISO52016_TBL_A_6" in tables
    assert "ISO52016_TBL_B_6" in tables
    assert tables["ISO52016_TBL_A_6"]["only_one_yes_possible"] is True
    assert tables["ISO52016_TBL_B_6"]["formula_application_default"] is True
    assert tables["ISO52016_TBL_B_6"]["fmod_t"] == pytest.approx(0.8)
    assert tables["ISO52016_TBL_B_6"]["fmod_sp"] == pytest.approx(0.5)
    assert tables["ISO52016_TBL_B_6"]["h_int_spec_w_m2k"] == pytest.approx(2.0)


def test_table_b6_spatial_temperature_averaging_defaults():
    defaults = get_table_b6_spatial_temperature_averaging_defaults()
    assert defaults == {
        "fmod_t": 0.8,
        "fmod_sp": 0.5,
        "h_int_spec_w_m2k": 2.0,
    }



def test_thermal_coupling_choice_tables():
    tables = get_thermal_coupling_choice_tables()
    assert "ISO52016_TBL_A_7" in tables
    assert "ISO52016_TBL_A_8" in tables
    assert "ISO52016_TBL_B_7" in tables
    assert "ISO52016_TBL_B_8" in tables
    assert tables["ISO52016_TBL_A_7"]["only_one_yes_per_application"] is True
    assert tables["ISO52016_TBL_B_7"]["default_selection"] == "thermally_uncoupled"
    assert tables["ISO52016_TBL_B_8"]["default_values_available"] is False


def test_table_b7_default_thermal_coupling_selection():
    assert get_table_b7_default_thermal_coupling_selection() == "thermally_uncoupled"


def test_table_b8_default_thermal_coupling_properties():
    data = get_table_b8_default_thermal_coupling_properties()
    assert data["default_values_available"] is False
    assert data["transmission_heat_transfer_between_zones"] == "not_applicable"
