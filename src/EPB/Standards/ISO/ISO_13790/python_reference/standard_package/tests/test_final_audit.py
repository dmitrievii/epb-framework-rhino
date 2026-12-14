from iso13790.final_audit import run_final_audit


def test_final_audit_all_non_header_rows_classified():
    audit = run_final_audit()
    assert audit["pass"] is True
    assert audit["unresolved_rows"] == 0
    assert audit["equations_implemented"] == audit["equations_total_non_header"]
    assert audit["tables_implemented"] + audit["tables_no_code"] == audit["tables_total_non_header"]
