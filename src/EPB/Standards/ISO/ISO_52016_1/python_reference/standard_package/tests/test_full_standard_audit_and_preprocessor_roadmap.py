from pathlib import Path

from standard_core.full_standard_audit_and_preprocessor_roadmap import (
    list_integration_roadmap_phases_v0_90,
    list_preprocessor_insertion_points_v0_90,
    load_full_standard_audit_and_preprocessor_roadmap_v0_90,
    summarize_full_standard_audit_v0_90,
    write_full_standard_audit_and_preprocessor_roadmap_report_files,
)


def test_full_audit_dataset_loads():
    data = load_full_standard_audit_and_preprocessor_roadmap_v0_90()
    assert data["audit_id"] == "v0.90_full_standard_audit_and_preprocessor_integration_roadmap"
    assert data["claim_gates"]["all_inventory_rows_classified"] is True
    assert data["claim_gates"]["all_equations_integrated_in_iso52016_core"] is False
    assert data["claim_gates"]["modular_preprocessor_architecture_required"] is True


def test_full_audit_summary_claims_are_conservative():
    summary = summarize_full_standard_audit_v0_90()
    assert summary["all_inventory_rows_classified"] is True
    assert summary["all_equations_implemented_or_explicitly_externalized"] is True
    assert summary["all_equations_integrated_in_iso52016_core"] is False
    assert summary["external_reference_required_count"] == 5
    assert summary["whole_standard_fully_validated_claim_allowed"] is False
    assert summary["legal_certification_claim_allowed"] is False


def test_preprocessor_points_cover_expected_packages():
    points = list_preprocessor_insertion_points_v0_90()
    packages = {point["preprocessor"] for point in points}
    expected = {
        "ISO 52010-1",
        "ISO 6946",
        "ISO 13786",
        "ISO 13370",
        "ISO 10077",
        "ISO 52022",
        "ISO 52016-3",
        "EN 16798-1",
        "ISO 13789",
    }
    assert expected.issubset(packages)
    climate = next(point for point in points if point["preprocessor"] == "ISO 52010-1")
    assert "hourly_solar_gains.py" in climate["target_code"]


def test_integration_roadmap_is_ordered():
    phases = list_integration_roadmap_phases_v0_90()
    assert phases[0]["phase"].startswith("P0")
    assert phases[-1]["phase"].startswith("P7")
    assert any("schema" in " ".join(phase["actions"]).lower() for phase in phases)


def test_report_writer_creates_files(tmp_path: Path):
    paths = write_full_standard_audit_and_preprocessor_roadmap_report_files(tmp_path)
    assert Path(paths["json"]).exists()
    assert Path(paths["md"]).exists()
    text = Path(paths["md"]).read_text(encoding="utf-8")
    assert "Preprocessor insertion points" in text
    assert "Integration roadmap" in text
