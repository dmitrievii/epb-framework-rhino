from standard_core.final_audit import check_public_docstrings


def test_public_api_docstrings_have_required_sections():
    result = check_public_docstrings()
    assert result['docstrings_failed'] == 0, result['missing_docstring_sections']
    assert result['public_functions_checked'] > 0
