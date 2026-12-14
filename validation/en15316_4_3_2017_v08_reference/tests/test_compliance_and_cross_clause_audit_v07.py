from __future__ import annotations

import csv
import json
from pathlib import Path

import pytest

from standard_core.compliance_check import (
    build_clause8_compliance_check,
    compare_method6_annual_orientation_irradiation,
)
from standard_core.cross_clause_audit import run_cross_clause_traceability_audit
from standard_core.schema_validation import _validate_compliance_cross_clause_case

ROOT = Path(__file__).resolve().parents[1]


def test_method6_orientation_comparison_normal_and_unit_ratio():
    result = compare_method6_annual_orientation_irradiation({"south": 1100.0, "east": 900.0}, 1000.0)
    assert result["comparison_performed"] is True
    assert result["orientations"]["south"]["ratio_to_horizontal"] == pytest.approx(1.1)
    assert result["orientations"]["east"]["ratio_to_horizontal"] == pytest.approx(0.9)
    assert result["standard_derived_pass_fail"] is None
    assert result["manual_qualitative_review_required"] is True


def test_method6_orientation_comparison_zero_boundary():
    result = compare_method6_annual_orientation_irradiation({"zero": 0.0}, 0.0)
    assert result["orientations"]["zero"]["ratio_to_horizontal"] is None
    assert result["orientations"]["zero"]["decimal_order_difference"] == 0


def test_method6_orientation_comparison_sign_and_invalid_inputs():
    with pytest.raises(ValueError):
        compare_method6_annual_orientation_irradiation({"south": -1.0}, 1000.0)
    with pytest.raises(ValueError):
        compare_method6_annual_orientation_irradiation({}, 1000.0)
    with pytest.raises(ValueError):
        compare_method6_annual_orientation_irradiation({"south": 1.0}, -1.0)


def test_clause8_method1_test_results_and_preferred_labelling():
    complete = build_clause8_compliance_check(1, {"solar_system_test_results_available": True, "inputs_labelled_on_product": False})
    assert complete["source_check_status"] == "complete"
    assert complete["product_labelling_preferred"] is True
    assert complete["legal_compliance_or_certification_claimed"] is False
    missing = build_clause8_compliance_check(1, {})
    assert missing["source_check_status"] == "external_reference_required"


def test_clause8_methods2_and3_default_and_product_bases():
    default = build_clause8_compliance_check(2, {"component_specification_basis": "default"})
    product = build_clause8_compliance_check(3, {"component_specification_basis": "product"})
    assert default["source_check_status"] == "complete"
    assert "source-permitted" in default["accuracy_note"]
    assert product["source_check_status"] == "complete"
    assert "gains accuracy" in product["accuracy_note"]
    assert build_clause8_compliance_check(2, {})["source_check_status"] == "external_reference_required"


def test_clause8_methods4_and5_require_pv_system_test_results():
    for method in (4, 5):
        assert build_clause8_compliance_check(method, {"photovoltaic_system_test_results_available": True})["source_check_status"] == "complete"
        assert build_clause8_compliance_check(method, {})["source_check_status"] == "external_reference_required"


def test_clause8_method6_performs_comparison_but_keeps_qualitative_review():
    result = build_clause8_compliance_check(6, {
        "photovoltaic_system_test_results_available": True,
        "orientation_annual_irradiation_kwh_m2": {"south": 1100.0, "north": 650.0},
        "horizontal_annual_global_irradiation_kwh_m2": 1000.0,
    })
    assert result["source_check_status"] == "complete_manual_qualitative_review_required"
    assert result["method6_irradiation_comparison"]["standard_derived_pass_fail"] is None
    assert result["legal_compliance_or_certification_claimed"] is False


def test_clause8_method6_missing_evidence_is_explicit():
    result = build_clause8_compliance_check(6, {"photovoltaic_system_test_results_available": True})
    assert result["source_check_status"] == "external_reference_required"
    assert result["missing_evidence"]


def test_clause8_invalid_inputs_rejected():
    with pytest.raises(ValueError):
        build_clause8_compliance_check(0, {})
    with pytest.raises(ValueError):
        build_clause8_compliance_check(2, {"component_specification_basis": "invented"})
    with pytest.raises(ValueError):
        build_clause8_compliance_check(4, {"photovoltaic_system_test_results_available": "yes"})


def test_cross_clause_audit_closes_all_six_methods_locally():
    result = run_cross_clause_traceability_audit(ROOT)
    assert result["package_local_pass"] is True
    assert set(result["methods"]) == {"1", "2", "3", "4", "5", "6"}
    assert result["unresolved_local_mappings"] == []
    assert all(item["package_local_pass"] for item in result["methods"].values())
    assert result["legal_compliance_or_certification_claimed"] is False


def test_cross_clause_audit_maps_inputs_equations_outputs_qc_and_compliance():
    result = run_cross_clause_traceability_audit(ROOT)
    for item in result["methods"].values():
        assert item["input_tables"]
        assert item["equations"]
        assert item["output_tables"]
        assert item["quality_control_procedure_implemented"] is True
        assert item["compliance_procedure_implemented"] is True
        assert item["runtime_external_evidence"]


def test_compliance_and_cross_clause_example_validates():
    data = json.loads((ROOT / "examples/compliance_cross_clause_case.json").read_text(encoding="utf-8"))
    assert _validate_compliance_cross_clause_case(data) == []
    schema = json.loads((ROOT / "schemas/compliance_cross_clause_case.schema.json").read_text(encoding="utf-8"))
    assert schema["properties"]["package_version"]["const"] == data["package_version"] == "v0.8_companion_TR_validation_and_external_reference_resolution"


def test_clause8_procedure_is_registered_implemented():
    with (ROOT / "audit_inventory/implementation_map.csv").open(encoding="utf-8", newline="") as handle:
        rows = {row["audit_id"]: row for row in csv.DictReader(handle)}
    row = rows["EN15316-4-3-PROC-COMPLIANCE"]
    assert row["status"] == "implemented"
    assert row["planned_artifact"] == "standard_core/compliance_check.py::build_clause8_compliance_check"


def test_source_manifest_records_local_pdf_identity_without_redistribution():
    data = json.loads((ROOT / "audit_inventory/source_manifest.json").read_text(encoding="utf-8"))
    assert data["source_sha256"] == "fcc2ddc6a391ae97b21d90a6d8fe80ef3a3739c8c74ee61b7c1ace8931b1ca40"
    assert data["source_size_bytes"] == 2441241
    assert data["pdf_pages"] == 108
    assert data["embedded_in_package"] is False
