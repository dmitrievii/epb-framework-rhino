from iso13790.annex_j import validate_monthly_heating, validate_monthly_cooling


def test_annex_j_monthly_heating_rows_pass():
    rows = validate_monthly_heating()
    assert all(r["pass"] for r in rows)


def test_annex_j_monthly_cooling_rows_pass():
    rows = validate_monthly_cooling()
    assert all(r["pass"] for r in rows)
