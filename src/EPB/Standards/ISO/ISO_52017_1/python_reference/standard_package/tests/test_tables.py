from standard_core.tables import ALLOWED_IMPLEMENTATION_STATUSES, STANDARD_METADATA, list_reference_tables


def test_status_vocabulary_contains_required_statuses():
    required = {'implemented','implemented_as_data','implemented_as_validation_reference','no_code_informative','no_code_explanatory','external_reference_required','not_yet_implemented'}
    assert set(ALLOWED_IMPLEMENTATION_STATUSES) == required


def test_standard_metadata():
    assert STANDARD_METADATA['standard'] == 'ISO 52017-1'
    assert STANDARD_METADATA['package_version'] == 'v1.0_final_audit_validated'


def test_reference_tables_are_listed():
    tables = list_reference_tables()
    assert len(tables) == 7
    assert {item.audit_id for item in tables} == {f'TB-52017-00{i}' for i in range(1, 8)}
    assert all(item.implementation_status == 'implemented_as_data' for item in tables)
