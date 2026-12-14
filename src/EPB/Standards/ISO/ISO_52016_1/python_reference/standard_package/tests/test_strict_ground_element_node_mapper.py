from __future__ import annotations

import json
from pathlib import Path

import pytest

from standard_core.preprocessor_contracts import GroundBoundaryContract, PreprocessorTraceabilityReference
from standard_core.strict_ground_element_node_mapper import (
    build_strict_ground_node_properties_from_contract_v0_93,
    example_strict_ground_element_v0_93,
    load_strict_ground_element_node_mapper_v0_93,
    map_ground_boundary_contract_to_strict_node_properties_v0_93,
    summarize_strict_ground_element_node_mapper_v0_93,
    validate_strict_ground_element_contract_v0_93,
    write_strict_ground_element_node_mapper_report_files,
)


def test_v093_dataset_loads() -> None:
    data = load_strict_ground_element_node_mapper_v0_93()
    assert data["audit_id"] == "v0.93_strict_ground_element_node_mapper_and_ground_contract_extension"
    assert data["claim_gates"]["equivalent_boundary_ground_route_allowed"] is False
    assert "heat_transfer_coefficient_w_k" in data["rejected_simplified_fields"]


def test_example_strict_ground_element_has_required_fields() -> None:
    record = example_strict_ground_element_v0_93()
    assert record["ground_model"] == "strict_iso52016_ground_nodes"
    assert "equivalent_boundary_temperature_c" not in record
    assert "heat_transfer_coefficient_w_k" not in record


def test_strict_ground_contract_validation_accepts_required_fields() -> None:
    result = validate_strict_ground_element_contract_v0_93(example_strict_ground_element_v0_93())
    assert result["passed"] is True
    assert result["eq_48_ready"] is True
    assert result["eq_49_ready"] is True
    assert result["eq_50_ready"] is True


def test_strict_ground_contract_rejects_equivalent_boundary_dummy_fields() -> None:
    record = example_strict_ground_element_v0_93()
    record["equivalent_boundary_temperature_c"] = 10.0
    with pytest.raises(ValueError, match="simplified equivalent-boundary"):
        validate_strict_ground_element_contract_v0_93(record)


def test_mapper_uses_eq_48_49_50_helpers() -> None:
    props = build_strict_ground_node_properties_from_contract_v0_93(example_strict_ground_element_v0_93())
    assert props["ground_model"] == "strict_iso52016_ground_nodes"
    assert props["conductances_eq48_w_m2k"]["h_pl1_w_m2k"] == 2.0
    assert props["conductances_eq48_w_m2k"]["h_pl2_w_m2k"] == 1.0
    assert props["virtual_ground_boundary_eq49"]["combined_external_conductance_w_m2k"] == 0.25
    assert props["heat_capacities_eq50_j_m2k"]["kappa_pl2_j_m2k"] == 120000.0
    assert props["heat_capacities_eq50_j_m2k"]["kappa_pl4_j_m2k"] == 80000.0
    assert set(props["audit_equations_used"]) == {"ISO52016_EQ_48", "ISO52016_EQ_49", "ISO52016_EQ_50A_TO_50F"}


def test_ground_boundary_contract_mapping_rejects_equivalent_boundary_route() -> None:
    simplified = {
        "contract_id": "bad_ground",
        "ground_elements": [{"element_id": "FLOOR", "heat_transfer_coefficient_w_k": 10.0, "equivalent_boundary_temperature_c": 10.0}],
    }
    with pytest.raises(ValueError):
        map_ground_boundary_contract_to_strict_node_properties_v0_93(simplified)


def test_ground_boundary_dataclass_mapping_accepts_strict_records() -> None:
    trace = PreprocessorTraceabilityReference(
        source_package="iso13370_test",
        source_standard="ISO 13370",
        source_version="v0",
        validation_status="validation_pending",
        audit_reference="strict_ground_test",
    )
    contract = GroundBoundaryContract(
        contract_id="ground_contract",
        source_standard="ISO 13370",
        ground_elements=(example_strict_ground_element_v0_93(),),
        traceability=trace,
    )
    mapped = map_ground_boundary_contract_to_strict_node_properties_v0_93(contract)
    assert mapped["elements_mapped"] == 1
    assert mapped["equivalent_boundary_ground_route_allowed"] is False
    assert mapped["facade_ready_for_extended_matrix_path"] is True


def test_ground_schema_is_strict_only() -> None:
    root = Path(__file__).resolve().parents[1]
    schema = json.loads((root / "schemas" / "ground_boundary.schema.json").read_text(encoding="utf-8"))
    item = schema["properties"]["ground_elements"]["items"]
    assert item["properties"]["ground_model"]["const"] == "strict_iso52016_ground_nodes"
    assert "heat_transfer_coefficient_w_k" not in item["properties"]
    assert "equivalent_boundary_temperature_c" not in item["properties"]
    assert "virtual_ground_layer_thermal_resistance_m2k_w" in item["required"]


def test_summary_reports_strict_only_policy() -> None:
    summary = summarize_strict_ground_element_node_mapper_v0_93()
    assert summary["strict_ground_route_active"] is True
    assert summary["equivalent_boundary_ground_route_allowed"] is False
    assert summary["eq48_used"] is True
    assert summary["eq49_used"] is True
    assert summary["eq50_used"] is True
    assert summary["remaining_controlled_omissions"]


def test_report_writer_creates_v093_files(tmp_path: Path) -> None:
    paths = write_strict_ground_element_node_mapper_report_files(tmp_path)
    assert set(paths) == {"json", "md"}
    assert Path(paths["json"]).exists()
    text = Path(paths["md"]).read_text(encoding="utf-8")
    assert "strict ground" in text.lower()
    assert "Equivalent-boundary ground route allowed: `False`" in text
