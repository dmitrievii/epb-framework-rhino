from standard_core.final_audit import inspect_public_api_docstrings


def test_public_api_docstrings_have_required_sections():
    result = inspect_public_api_docstrings("standard_core")
    assert result["docstrings_failed"] == 0, result["missing_sections"]
    assert result["public_functions_checked"] >= 1
