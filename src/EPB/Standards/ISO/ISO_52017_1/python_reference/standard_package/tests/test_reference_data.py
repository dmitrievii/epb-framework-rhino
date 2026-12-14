import csv
import json
from pathlib import Path

from standard_core.tables import (
    get_epb_module_references,
    get_reference_table,
    get_reference_templates,
    list_input_quantities,
    list_output_quantities,
    list_reference_tables,
    load_reference_data,
    lookup_subscript,
    lookup_symbol,
    reference_data_path,
)


def test_reference_data_file_exists():
    path = reference_data_path()
    assert path.exists()
    payload = json.loads(path.read_text(encoding='utf-8'))
    assert payload['metadata']['package_version'] == 'v0.18_external_model_output_adapter'
    assert 'symbols' in payload and 'subscripts' in payload


def test_all_table_inventory_rows_are_structured_data():
    root = Path(__file__).resolve().parents[1]
    with (root / 'audit_inventory' / 'table_inventory.csv').open(newline='', encoding='utf-8') as handle:
        rows = list(csv.DictReader(handle))
    assert len(rows) == 7
    assert all(row['implementation_status'] == 'implemented_as_data' for row in rows)
    assert all(row['test_status'] == 'implemented' for row in rows)
    assert {row['audit_id'] for row in rows} == {item.audit_id for item in list_reference_tables()}


def test_get_reference_table_by_audit_id():
    record = get_reference_table('TB-52017-004')
    assert record.table_number == 'Table 2'
    assert record.records_key == 'output_quantities'


def test_symbol_lookup_preserves_units_and_duplicates():
    area = lookup_symbol('A')
    assert len(area) == 1
    assert area[0].quantity == 'area'
    assert area[0].unit == 'm2'
    rho = lookup_symbol('rho')
    assert {item.quantity for item in rho} == {'reflectance', 'density'}
    assert {item.unit for item in rho} == {'dimensionless', 'kg/m3'}


def test_subscript_lookup():
    op = lookup_subscript('op')
    assert len(op) == 1
    assert op[0].term == 'operative'
    c_entries = lookup_subscript('c')
    assert len(c_entries) == 2


def test_output_quantity_metadata():
    outputs = list_output_quantities()
    symbols = {item.symbol: item for item in outputs if item.symbol}
    assert symbols['theta_int_op'].unit == 'degC'
    assert symbols['Phi_HC_ld'].unit == 'W'
    assert symbols['G_DHU_ld'].validity_interval == '-infinity to infinity'


def test_input_quantity_metadata():
    inputs = list_input_quantities()
    names = {item.name for item in inputs}
    assert 'Geometrical data' in names
    assert 'Operating and boundary conditions' in names
    assert any(item.symbol == 'theta_int_op' for item in inputs)


def test_epb_module_metadata():
    modules = get_epb_module_references()
    assert {item.module_code for item in modules} == {'M2-2', 'M2-3', 'M3-3', 'M4-3', 'M6-3', 'M7-3'}
    assert any(item.module_code == 'M2-3' and 'free indoor' in item.role for item in modules)


def test_annex_reference_templates_have_no_specific_choices():
    templates = get_reference_templates()
    assert {item.table_number for item in templates} == {'Table A.1', 'Table B.1'}
    assert all(item.contains_specific_choices is False for item in templates)


def test_empty_lookup_inputs_raise():
    import pytest
    with pytest.raises(ValueError):
        lookup_symbol('')
    with pytest.raises(ValueError):
        lookup_subscript('')


def test_load_reference_data_top_level_counts():
    payload = load_reference_data()
    assert len(payload['symbols']) >= 40
    assert len(payload['subscripts']) >= 45
    assert len(payload['output_quantities']) == 7
    assert len(payload['input_quantities']) == 8
