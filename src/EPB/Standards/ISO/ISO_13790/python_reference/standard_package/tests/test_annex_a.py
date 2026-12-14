from iso13790.annex_a import (
    CEN_INDISPENSABLE_REFERENCED_DOCUMENTS,
    TABLE_A_1_NORMATIVE_REFERENCE_ROUTES,
    en_iso_variant_rule,
    find_reference_routes,
    run_annex_a_self_checks,
    select_reference_route,
    select_routes_for_region,
    validate_cen_document_list,
)


def test_table_a1_route_count_and_core_routes():
    assert len(TABLE_A_1_NORMATIVE_REFERENCE_ROUTES) == 26
    glazing = find_reference_routes(clause="8.3.2", subject_contains="glazing")[0]
    assert select_reference_route(glazing, "CEN") == ("EN 673",)
    assert select_reference_route(glazing, "elsewhere") == ("ISO 10292",)


def test_cen_route_map_and_document_validation():
    routes = select_routes_for_region("CEN")
    assert any(key.startswith("7.2.3") and "EN 15265" in value for key, value in routes.items())
    complete = validate_cen_document_list(CEN_INDISPENSABLE_REFERENCED_DOCUMENTS)
    assert complete["complete"] is True
    incomplete = validate_cen_document_list(CEN_INDISPENSABLE_REFERENCED_DOCUMENTS[:-1])
    assert incomplete["complete"] is False
    assert "EN 15316-3-1:2007" in incomplete["missing"]


def test_en_iso_variant_rule():
    assert en_iso_variant_rule("CEN", "ISO 123", "EN ISO 123") == "EN ISO 123"
    assert en_iso_variant_rule("elsewhere", "ISO 123", "EN ISO 123") == "ISO 123"


def test_annex_a_self_checks_pass():
    result = run_annex_a_self_checks()
    assert result["all_checks_pass"] is True
    assert result["implemented_annex_a_table_count"] == 1
