from pathlib import Path

import pytest

from standard_core.annex_c import (
    corrected_extended_fraction,
    get_annex_c_radiation_threshold_klux,
    get_annex_c_state_position,
    list_annex_c_radiation_levels,
    list_annex_c_state_positions,
    load_annex_c_records,
    resolve_annex_c_state_table,
)
from standard_core.tables import implemented_table_ids

ROOT = Path(__file__).resolve().parents[1]


def test_annex_c_loader_rejects_invalid_filename():
    with pytest.raises(ValueError):
        load_annex_c_records("control_types.csv", ROOT)


def test_annex_c_radiation_table_lookup():
    rows = list_annex_c_radiation_levels(ROOT)
    assert len(rows) == 12
    scenario_ids = {row["scenario_id"] for row in rows}
    assert "ExRoChr-AUT-RES" in scenario_ids
    assert "ExVen-MOT-OFF" in scenario_ids
    assert get_annex_c_radiation_threshold_klux("ExRoChr-AUT-RES", "CO", "TV", "RH", ROOT) == 15.0
    assert get_annex_c_radiation_threshold_klux("ExVen-MOT-OFF", "CO", "TV", "RL", ROOT) == 17.5
    assert get_annex_c_radiation_threshold_klux("ExRoChr-MAN-RES", "NE", "TH", "RH", ROOT) == 72.5


def test_annex_c_state_positions_have_expected_count():
    rows = list_annex_c_state_positions(ROOT)
    assert len(rows) == 184
    assert {row["audit_id"] for row in rows}.issuperset({
        "ISO52016-3-TBL-C2", "ISO52016-3-TBL-C3", "ISO52016-3-TBL-C4", "ISO52016-3-TBL-C5"
    })


def test_annex_c_resolve_state_table():
    assert resolve_annex_c_state_table("external_or_integrated_roller_or_chromogenic", "residential", ROOT) == "Table C.2"
    assert resolve_annex_c_state_table("external_or_integrated_venetian", "residential", ROOT) == "Table C.3"
    assert resolve_annex_c_state_table("external_or_integrated_roller_or_chromogenic", "office", ROOT) == "Table C.4"
    assert resolve_annex_c_state_table("external_or_integrated_venetian", "office", ROOT) == "Table C.5"


def test_annex_c_state_position_lookup():
    c2 = get_annex_c_state_position("Table C.2", "manual", 6, ROOT)
    assert c2["state_identifier"] == "DA-NE-TH-RH-GX-LN"
    assert float(c2["fraction_extended_by_rule"]) == 1.0
    assert float(c2["occupant_correction_fraction"]) == -0.40
    assert c2["state_extension_number_for_extended_part"] == "1"

    c3 = get_annex_c_state_position("Table C.3", "automated", 19, ROOT)
    assert float(c3["fraction_extended_by_rule"]) == 1.0
    assert c3["state_extension_number_for_extended_part"] == "3"

    c5 = get_annex_c_state_position("Table C.5", "manual", 15, ROOT)
    assert float(c5["fraction_extended_by_rule"]) == -0.40
    assert float(c5["occupant_correction_fraction"]) == -0.40
    assert c5["comments"].startswith("Flattened Annex C")


def test_corrected_extended_fraction_does_not_clamp():
    assert corrected_extended_fraction(1.0, -0.2) == pytest.approx(0.8)
    assert corrected_extended_fraction(-0.4, -0.4) == pytest.approx(-0.8)


def test_annex_c_invalid_lookups_raise():
    with pytest.raises(ValueError):
        get_annex_c_radiation_threshold_klux("ExRoChr-AUT-RES", "HE", "TV", "RH", ROOT)
    with pytest.raises(KeyError):
        get_annex_c_radiation_threshold_klux("missing", "CO", "TV", "RH", ROOT)
    with pytest.raises(ValueError):
        get_annex_c_state_position("Table C.2", "semi_auto", 1, ROOT)
    with pytest.raises(ValueError):
        get_annex_c_state_position("Table C.2", "manual", 24, ROOT)
    with pytest.raises(KeyError):
        resolve_annex_c_state_table("internal_blind", "office", ROOT)


def test_implemented_table_ids_include_annex_c():
    implemented = implemented_table_ids(ROOT)
    assert {"ISO52016-3-TBL-C1", "ISO52016-3-TBL-C2", "ISO52016-3-TBL-C3", "ISO52016-3-TBL-C4", "ISO52016-3-TBL-C5"}.issubset(implemented)
