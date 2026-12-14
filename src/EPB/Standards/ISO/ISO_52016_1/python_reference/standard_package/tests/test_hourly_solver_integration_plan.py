from __future__ import annotations

import json
from pathlib import Path

import pytest

from standard_core.hourly_solver_integration_plan import (
    HourlySolverIntegrationStep,
    assess_hourly_solver_integration_readiness,
    build_hourly_solver_module_dependency_graph,
    get_hourly_solver_integration_step,
    list_hourly_solver_integration_steps,
    load_hourly_solver_integration_plan,
    summarize_hourly_solver_integration_plan_clause_6_5,
    write_hourly_solver_integration_plan_report_files,
)


def test_load_hourly_solver_integration_plan():
    data = load_hourly_solver_integration_plan()
    assert data["package_version"] == "v0.45_hourly_solver_integration_plan_clause_6_5"
    assert data["clause"] == "6.5"
    assert "matrix_assembler_a_b" in data["minimum_required_artifacts"]
    assert "hourly_key_monthly_data_from_hourly_output_clause_6_5_15" in data["existing_helper_artifacts"]


def test_list_hourly_solver_integration_steps():
    steps = list_hourly_solver_integration_steps()
    assert len(steps) == 8
    assert all(isinstance(step, HourlySolverIntegrationStep) for step in steps)
    assert [step.step_id for step in steps] == [f"HIS-{index:02d}" for index in range(1, 9)]
    assert all(step.required_artifacts or step.produced_artifacts for step in steps)


def test_get_hourly_solver_integration_step():
    step = get_hourly_solver_integration_step("HIS-02")
    assert step.clause_reference == "6.5.6.1"
    assert "node_vector_definition" in step.required_artifacts
    with pytest.raises(KeyError):
        get_hourly_solver_integration_step("HIS-99")


def test_dependency_graph_contains_matrix_step():
    graph = build_hourly_solver_module_dependency_graph()
    ids = {node["id"] for node in graph["nodes"]}
    assert "HIS-03" in ids
    edges = graph["edges"]
    assert any(edge["to"] == "HIS-03" and edge["edge_type"] == "existing_helper_dependency" for edge in edges)
    assert any(edge["from"] == "HIS-04" and edge["edge_type"] == "produces" for edge in edges)


def test_readiness_reports_missing_matrix_assembler():
    status = assess_hourly_solver_integration_readiness([])
    assert status["ready_for_full_hourly_solver_implementation"] is False
    assert status["status"] == "integration_plan_only_not_full_solver"
    assert "matrix_assembler_a_b" in status["missing_required_artifacts"]
    assert any(row["step_id"] == "HIS-03" and row["ready"] is False for row in status["step_status"])


def test_readiness_accepts_mapping_flags():
    available = {artifact: True for artifact in load_hourly_solver_integration_plan()["minimum_required_artifacts"]}
    status = assess_hourly_solver_integration_readiness(available)
    assert status["ready_for_full_hourly_solver_implementation"] is True
    assert status["missing_required_artifacts"] == []


def test_summary_keeps_solver_blocked_by_default():
    summary = summarize_hourly_solver_integration_plan_clause_6_5({"include_steps": False})
    assert summary["package_version"] == "v0.45_hourly_solver_integration_plan_clause_6_5"
    assert summary["readiness"]["status"] == "integration_plan_only_not_full_solver"
    assert summary["release_gate"].startswith("no_full_solver")
    assert "integration_steps" not in summary
    assert "dependency_graph" in summary


def test_summary_can_include_steps_and_exclude_graph():
    summary = summarize_hourly_solver_integration_plan_clause_6_5({"include_steps": True, "include_dependency_graph": False})
    assert len(summary["integration_steps"]) == 8
    assert "dependency_graph" not in summary


def test_write_hourly_solver_integration_plan_report_files(tmp_path: Path):
    summary = summarize_hourly_solver_integration_plan_clause_6_5({"include_steps": False})
    paths = write_hourly_solver_integration_plan_report_files(summary, tmp_path, "solver_plan")
    assert Path(paths["json_report_path"]).exists()
    assert Path(paths["markdown_report_path"]).exists()
    data = json.loads(Path(paths["json_report_path"]).read_text(encoding="utf-8"))
    assert data["package_version"] == "v0.45_hourly_solver_integration_plan_clause_6_5"


def test_example_contains_hourly_solver_integration_plan_block():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    block = example.get("hourly_solver_integration_plan_clause_6_5")
    assert isinstance(block, dict)
    assert block["include_steps"] is True
    assert "matrix_assembler_a_b" not in block.get("available_artifacts", [])
