from __future__ import annotations

import json
from pathlib import Path

import pytest

from standard_core.compliance_check import (
    assess_compliance_check_readiness_8,
    build_calculation_procedure_compliance_row_8,
    build_input_source_compliance_row_8,
    get_clause8_compliance_check_requirements,
    load_compliance_check_metadata,
    summarize_compliance_check_clause_8,
    write_compliance_check_report_files,
)


def test_metadata_loads_clause8_requirements():
    metadata = load_compliance_check_metadata()
    assert metadata["clause"] == "8"
    assert "input_data_correctness" in metadata["compliance_check_requirements"]
    assert "legal or regulatory compliance" in metadata["known_limitations"][1]


def test_requirements_include_input_and_delegated_epb_checks():
    requirements = get_clause8_compliance_check_requirements()
    assert "calculation_procedure_applicability" in requirements
    assert "input_data_correctness" in requirements
    assert "delegated_epb_standard_checks" in requirements


def test_input_source_row_reports_external_reference_blocker():
    row = build_input_source_compliance_row_8(
        input_source_id="hourly_climate",
        source_type="epb_standard",
        source_reference="M1-13 hourly climate data",
        check_status="external_reference_required",
    )
    assert row["blocker"] == "input_source_requires_external_reference_check"


def test_input_source_row_rejects_unknown_status():
    with pytest.raises(ValueError, match="check_status"):
        build_input_source_compliance_row_8(
            input_source_id="x",
            source_type="local_input",
            source_reference="case file",
            check_status="invented_status",
        )


def test_procedure_row_reports_assumption_blocker():
    row = build_calculation_procedure_compliance_row_8(
        procedure_id="monthly_energy_need_core",
        standard_reference="6.6.4",
        applicable=True,
        applied_correctly=True,
        assumptions_checked=False,
    )
    assert row["check_status"] == "requires_attention"
    assert row["blockers"] == ["procedure_assumptions_not_checked"]


def test_procedure_row_rejects_non_boolean_flags():
    with pytest.raises(ValueError, match="applicable"):
        build_calculation_procedure_compliance_row_8(
            procedure_id="p",
            standard_reference="8",
            applicable="yes",  # type: ignore[arg-type]
            applied_correctly=True,
        )


def test_readiness_classifies_external_reference_only_blockers():
    input_row = build_input_source_compliance_row_8(
        input_source_id="climate",
        source_type="epb_standard",
        source_reference="M1-13",
        check_status="external_reference_required",
    )
    procedure_row = build_calculation_procedure_compliance_row_8(
        procedure_id="reporting_only",
        standard_reference="7.1",
        applicable=True,
        applied_correctly=True,
        assumptions_checked=True,
    )
    readiness = assess_compliance_check_readiness_8([input_row], [procedure_row], [])
    assert readiness["status"] == "external_reference_required"
    assert readiness["ready_from_supplied_evidence"] is False


def test_summary_reports_external_reference_required_for_delegated_epb_checks():
    summary = summarize_compliance_check_clause_8(
        {
            "input_source_checks": [
                {
                    "input_source_id": "annex_b_defaults",
                    "source_type": "annex_a_b_choice",
                    "source_reference": "explicit case file",
                    "check_status": "checked",
                }
            ],
            "calculation_procedure_checks": [
                {
                    "procedure_id": "clause_7_1_report",
                    "standard_reference": "7.1",
                    "applicable": True,
                    "applied_correctly": True,
                    "assumptions_checked": True,
                }
            ],
            "delegated_epb_checks": [
                {
                    "module": "M1-13",
                    "source_reference": "hourly climate preprocessing",
                    "check_status": "external_reference_required",
                }
            ],
        }
    )
    assert summary["clause"] == "8"
    assert summary["compliance_check_status"] == "external_reference_required"
    assert "delegated_epb_standard_check_incomplete" in summary["readiness"]["blockers"]


def test_summary_complete_from_supplied_evidence():
    summary = summarize_compliance_check_clause_8(
        {
            "input_source_checks": [
                {
                    "input_source_id": "explicit_geometry",
                    "source_type": "local_input",
                    "source_reference": "examples/minimal_case_example.json",
                    "check_status": "checked",
                    "evidence_reference": "tests/test_schemas.py",
                }
            ],
            "calculation_procedure_checks": [
                {
                    "procedure_id": "clause_8_scaffold",
                    "standard_reference": "8",
                    "applicable": True,
                    "applied_correctly": True,
                    "assumptions_checked": True,
                }
            ],
            "delegated_epb_checks": [],
        }
    )
    assert summary["compliance_check_status"] == "complete_from_supplied_evidence"


def test_write_compliance_report_files(tmp_path: Path):
    summary = summarize_compliance_check_clause_8(
        {
            "input_source_checks": [
                {
                    "input_source_id": "explicit_geometry",
                    "source_type": "local_input",
                    "source_reference": "case file",
                    "check_status": "checked",
                }
            ],
            "calculation_procedure_checks": [
                {
                    "procedure_id": "clause_8_scaffold",
                    "standard_reference": "8",
                    "applicable": True,
                    "applied_correctly": True,
                    "assumptions_checked": True,
                }
            ],
        }
    )
    paths = write_compliance_check_report_files(summary, tmp_path, "clause8")
    assert json.loads(Path(paths["json_report_path"]).read_text(encoding="utf-8"))["clause"] == "8"
    assert "Clause 8 compliance-check report scaffold" in Path(paths["markdown_report_path"]).read_text(encoding="utf-8")
