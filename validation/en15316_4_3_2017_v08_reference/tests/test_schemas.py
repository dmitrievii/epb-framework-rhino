from __future__ import annotations
import json
from pathlib import Path
from standard_core.schema_validation import _validate_minimal_case, _validate_core_equation_case, _validate_annex_equation_case, _validate_v05_source_blocker_case, _validate_method3_iteration_quality_control_case
ROOT=Path(__file__).resolve().parents[1]

def test_audit_example_validates_against_v02_contract():
    data=json.loads((ROOT/'examples/minimal_case_example.json').read_text(encoding='utf-8')); assert _validate_minimal_case(data)==[]

def test_core_equation_smoke_example_validates_against_v02_contract():
    data=json.loads((ROOT/'examples/core_equation_smoke_case.json').read_text(encoding='utf-8')); assert _validate_core_equation_case(data)==[]

def test_schema_and_examples_match_standard_and_version():
    for schema_name,example_name in [('minimal_case.schema.json','minimal_case_example.json'),('core_equation_case.schema.json','core_equation_smoke_case.json')]:
        schema=json.loads((ROOT/'schemas'/schema_name).read_text(encoding='utf-8')); example=json.loads((ROOT/'examples'/example_name).read_text(encoding='utf-8'))
        assert schema['properties']['standard']['const']==example['standard']=='BS EN 15316-4-3:2017'
        assert schema['properties']['package_version']['const']==example['package_version']=='v0.8_companion_TR_validation_and_external_reference_resolution'


def test_table_lookup_example_validates():
    from standard_core.schema_validation import _validate_table_lookup_case
    data=json.loads((ROOT/"examples"/"table_lookup_case.json").read_text(encoding="utf-8"))
    assert _validate_table_lookup_case(data)==[]


def test_annex_f_auxiliary_example_validates():
    data=json.loads((ROOT/'examples/annex_f_auxiliary_case.json').read_text(encoding='utf-8'))
    assert _validate_annex_equation_case(data)==[]


def test_v05_source_blocker_example_validates():
    data=json.loads((ROOT/'examples/remaining_source_blockers_case.json').read_text(encoding='utf-8'))
    assert _validate_v05_source_blocker_case(data)==[]
    schema=json.loads((ROOT/'schemas/remaining_source_blockers_case.schema.json').read_text(encoding='utf-8'))
    assert schema['properties']['package_version']['const']==data['package_version']=='v0.8_companion_TR_validation_and_external_reference_resolution'


def test_v07_method3_iteration_quality_control_example_validates():
    data=json.loads((ROOT/'examples/method3_iteration_quality_control_case.json').read_text(encoding='utf-8'))
    assert _validate_method3_iteration_quality_control_case(data)==[]
    schema=json.loads((ROOT/'schemas/method3_iteration_quality_control_case.schema.json').read_text(encoding='utf-8'))
    assert schema['properties']['package_version']['const']==data['package_version']=='v0.8_companion_TR_validation_and_external_reference_resolution'
