import csv
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def rows(name):
    with (ROOT / 'audit_inventory' / name).open(newline='', encoding='utf-8') as f:
        return list(csv.DictReader(f))


def test_inventory_files_exist():
    for name in ['equation_inventory.csv', 'table_inventory.csv', 'clause_register.csv', 'implementation_map.csv', 'extraction_notes.md']:
        assert (ROOT / 'audit_inventory' / name).exists()


def test_equation_inventory_has_required_columns():
    required = ['audit_id','standard','clause','annex','page','equation_number','topic','normative_status','short_description','input_variables','output_variables','units','time_basis','planned_module','planned_function','implementation_status','test_status','validation_status','comments']
    with (ROOT / 'audit_inventory' / 'equation_inventory.csv').open(newline='', encoding='utf-8') as f:
        reader = csv.DictReader(f)
        assert reader.fieldnames == required
        data = list(reader)
    assert len(data) == 34
    assert data[0]['equation_number'] == '(1)'
    assert data[-1]['equation_number'] == '(34)'


def test_table_inventory_has_required_columns():
    required = ['audit_id','standard','clause','annex','page','table_number','table_title','topic','normative_status','planned_module','implementation_status','test_status','comments']
    with (ROOT / 'audit_inventory' / 'table_inventory.csv').open(newline='', encoding='utf-8') as f:
        reader = csv.DictReader(f)
        assert reader.fieldnames == required
        data = list(reader)
    assert len(data) >= 5


def test_status_values_are_allowed():
    allowed = {'implemented','implemented_as_data','implemented_as_validation_reference','no_code_informative','no_code_explanatory','external_reference_required','not_yet_implemented'}
    for name in ['equation_inventory.csv', 'table_inventory.csv']:
        for row in rows(name):
            assert row['implementation_status'] in allowed
