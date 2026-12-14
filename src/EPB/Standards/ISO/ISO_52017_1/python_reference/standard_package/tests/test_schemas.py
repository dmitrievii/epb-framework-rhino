from pathlib import Path

from standard_core.schema_validation import validate_json_file_against_schema

ROOT = Path(__file__).resolve().parents[1]


def test_example_validates_against_schema():
    errors = validate_json_file_against_schema(ROOT / 'examples' / 'minimal_case_example.json', ROOT / 'schemas' / 'minimal_case.schema.json')
    assert errors == []


def test_supplementary_procedure_example_validates_against_schema():
    errors = validate_json_file_against_schema(ROOT / 'examples' / 'calculation_procedure_scaffold_example.json', ROOT / 'schemas' / 'minimal_case.schema.json')
    assert errors == []


def test_supplementary_global_balance_example_validates_against_schema():
    errors = validate_json_file_against_schema(ROOT / 'examples' / 'global_balance_assembly_example.json', ROOT / 'schemas' / 'minimal_case.schema.json')
    assert errors == []


def test_invalid_model_is_rejected():
    data_path = ROOT / 'examples' / 'minimal_case_example.json'
    schema_path = ROOT / 'schemas' / 'minimal_case.schema.json'
    import json, tempfile
    data = json.loads(data_path.read_text(encoding='utf-8'))
    data['model'] = 'unsupported'
    with tempfile.NamedTemporaryFile('w', suffix='.json', delete=False, encoding='utf-8') as handle:
        json.dump(data, handle)
        temp_name = handle.name
    try:
        errors = validate_json_file_against_schema(temp_name, schema_path)
        assert errors
    finally:
        Path(temp_name).unlink(missing_ok=True)


def test_supplementary_external_boundary_example_validates_against_schema():
    errors = validate_json_file_against_schema(ROOT / 'examples' / 'surface_air_external_boundary_builder_example.json', ROOT / 'schemas' / 'minimal_case.schema.json')
    assert errors == []


def test_all_examples_validate_against_schema():
    schema = ROOT / 'schemas' / 'minimal_case.schema.json'
    for example_path in sorted((ROOT / 'examples').glob('*.json')):
        errors = validate_json_file_against_schema(example_path, schema)
        assert errors == [], f"{example_path.name}: {errors}"
