"""Controlled integration-plan helpers for the ISO 52016-1 Clause 6.5 hourly solver."""

from __future__ import annotations

import json
from dataclasses import dataclass
from pathlib import Path
from typing import Any, Mapping, Sequence

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause65_hourly_solver_integration_plan.json"


@dataclass(frozen=True)
class HourlySolverIntegrationStep:
    """
    Summary:
        Immutable implementation-plan record for one Clause 6.5 hourly solver integration step.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5
        Table/Equation: Clause 6.5 hourly calculation procedure integration plan
        Audit ID: ISO52016_PROC_6_5_HOURLY_SOLVER_INTEGRATION_PLAN

    Fields:
        step_id:
            Type: str
            Unit: identifier
            Meaning: Stable integration-step identifier.
            Required: yes
            Default: none
            Valid range: HIS-01 to HIS-08 in the v0.45 data file.
        clause_reference:
            Type: str
            Unit: standard reference
            Meaning: Clause or subclause that motivates the step.
            Required: yes
            Default: none
            Valid range: Non-empty ISO 52016-1 clause reference string.
        title:
            Type: str
            Unit: text
            Meaning: Human-readable step title.
            Required: yes
            Default: none
            Valid range: Non-empty text.
        implementation_status:
            Type: str
            Unit: status
            Meaning: Current implementation status of this integration step.
            Required: yes
            Default: planned
            Valid range: planned, implemented, blocked, or external_reference_required.
        depends_on:
            Type: list[str]
            Unit: artifact identifiers
            Meaning: Existing helper artifacts needed by the step.
            Required: yes
            Default: empty list
            Valid range: Existing v0.45 helper artifact identifiers.
        required_artifacts:
            Type: list[str]
            Unit: artifact identifiers
            Meaning: New artifacts required before this step can become runnable.
            Required: yes
            Default: empty list
            Valid range: Explicit integration-plan artifact identifiers.
        produced_artifacts:
            Type: list[str]
            Unit: artifact identifiers
            Meaning: Artifacts expected from the step.
            Required: yes
            Default: empty list
            Valid range: Explicit integration-plan artifact identifiers.
        blocker_if_missing:
            Type: str
            Unit: text
            Meaning: Reason this step cannot be skipped.
            Required: yes
            Default: none
            Valid range: Non-empty text.

    Validation:
        - Tests verify the step register has stable identifiers HIS-01 to HIS-08.
        - Tests verify each step has at least one required or produced artifact.
        - Tests verify the dataclass is immutable.

    Used by:
        - standard_core.hourly_solver_integration_plan.list_hourly_solver_integration_steps
        - standard_core.hourly_solver_integration_plan.get_hourly_solver_integration_step
        - standard_core.hourly_solver_integration_plan.build_hourly_solver_module_dependency_graph
    """

    step_id: str
    clause_reference: str
    title: str
    implementation_status: str
    depends_on: tuple[str, ...]
    required_artifacts: tuple[str, ...]
    produced_artifacts: tuple[str, ...]
    blocker_if_missing: str


def _doc(summary: str, clause: str, equation_table: str, audit_id: str, mathematical_form: str, returns: str, tests: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: {clause}
        Annex: None
        Equation/Table: {equation_table}
        Audit ID: {audit_id}
        Normative status: implementation planning scaffold for normative hourly calculation procedure

    Mathematical form:
        {mathematical_form}

    Parameters:
        input_data:
            Type: dict[str, object]
            Unit: dimensionless metadata
            Meaning: Optional explicit integration-plan input, available-artifact flags, and reporting options.
            Valid range: Object with explicit available_artifacts, include_steps, and target_solver_scope fields where used.
            Source: caller or example JSON.
        available_artifacts:
            Type: list[str] | dict[str, bool]
            Unit: artifact identifiers
            Meaning: Explicit artifacts currently available for the future full hourly solver.
            Valid range: Known integration-plan artifact names.
            Source: caller.
        step_id:
            Type: str
            Unit: identifier
            Meaning: Stable integration-step identifier.
            Valid range: HIS-01 to HIS-08.
            Source: data/clause65_hourly_solver_integration_plan.json.

    Returns:
        Type: {returns}
        Unit: dimensionless planning metadata
        Meaning: Hourly solver integration-plan data, dependency graph, readiness status, or generated file paths.

    Assumptions:
        - This module is an integration-plan scaffold only; it does not solve Equation (37).
        - Existing helper modules remain isolated and audited until a controlled matrix assembly is implemented.
        - Full Clause 7.2 verification remains blocked until the full hourly solver and reference input package are available.

    Sign convention:
        - No heat-flow sign convention is evaluated by this planning scaffold.
        - Future implementation must preserve the positive heating / negative cooling convention already documented in hourly load-control helpers.

    Unit convention:
        - Returned fields are metadata and status flags.
        - Numerical thermal units remain in the already implemented helper modules and future solver schemas.

    Applicability:
        - Applies to planning the future full ISO 52016-1 Clause 6.5 hourly solver integration.
        - Suitable for audit traceability before implementing the matrix assembler and time-loop driver.

    Limitations:
        - Does not calculate internal air temperature, operative temperature, heating load, cooling load, or energy need.
        - Does not make Clause 7.2 verification cases runnable.
        - Does not reproduce copyrighted formula or table bodies.

    Raises:
        KeyError: If a requested step_id is unknown.
        ValueError: If input metadata are structurally invalid.
        OSError: If report file writing fails for filesystem reasons.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - not_applicable_integration_plan_only

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


def _available_set(available_artifacts: Sequence[str] | Mapping[str, bool] | None) -> set[str]:
    if available_artifacts is None:
        return set()
    if isinstance(available_artifacts, Mapping):
        return {str(key) for key, value in available_artifacts.items() if bool(value)}
    if isinstance(available_artifacts, (str, bytes)):
        raise ValueError("available_artifacts must be a list of strings or an object of boolean flags")
    return {str(item) for item in available_artifacts}


def load_hourly_solver_integration_plan() -> dict[str, Any]:
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if not isinstance(data.get("integration_steps"), list):
        raise ValueError("integration_steps must be a list")
    return data


load_hourly_solver_integration_plan.__doc__ = _doc(
    "Load the v0.45 Clause 6.5 hourly solver integration-plan metadata.",
    "6.5",
    "Clause 6.5 hourly solver integration plan",
    "ISO52016_PROC_6_5_HOURLY_SOLVER_INTEGRATION_PLAN",
    "Read-only JSON metadata lookup; no thermal equation is evaluated.",
    "dict[str, object]",
    "tests/test_hourly_solver_integration_plan.py::test_load_hourly_solver_integration_plan",
    "load_hourly_solver_integration_plan()['package_version']",
    "'v0.45_hourly_solver_integration_plan_clause_6_5'",
)


def list_hourly_solver_integration_steps() -> list[HourlySolverIntegrationStep]:
    data = load_hourly_solver_integration_plan()
    steps: list[HourlySolverIntegrationStep] = []
    for row in data["integration_steps"]:
        steps.append(HourlySolverIntegrationStep(
            step_id=str(row["step_id"]),
            clause_reference=str(row["clause_reference"]),
            title=str(row["title"]),
            implementation_status=str(row["implementation_status"]),
            depends_on=tuple(str(item) for item in row.get("depends_on", [])),
            required_artifacts=tuple(str(item) for item in row.get("required_artifacts", [])),
            produced_artifacts=tuple(str(item) for item in row.get("produced_artifacts", [])),
            blocker_if_missing=str(row["blocker_if_missing"]),
        ))
    return steps


list_hourly_solver_integration_steps.__doc__ = _doc(
    "Return all Clause 6.5 hourly solver integration steps as immutable dataclass records.",
    "6.5",
    "Hourly solver integration step register",
    "ISO52016_PROC_6_5_INTEGRATION_STEP_REGISTER",
    "JSON step rows are transformed into immutable metadata records.",
    "list[HourlySolverIntegrationStep]",
    "tests/test_hourly_solver_integration_plan.py::test_list_hourly_solver_integration_steps",
    "len(list_hourly_solver_integration_steps())",
    "8",
)


def get_hourly_solver_integration_step(step_id: str) -> HourlySolverIntegrationStep:
    for step in list_hourly_solver_integration_steps():
        if step.step_id == step_id:
            return step
    raise KeyError(f"Unknown hourly solver integration step_id: {step_id}")


get_hourly_solver_integration_step.__doc__ = _doc(
    "Return one Clause 6.5 hourly solver integration step by identifier.",
    "6.5",
    "Hourly solver integration step lookup",
    "ISO52016_PROC_6_5_INTEGRATION_STEP_LOOKUP",
    "Exact-key lookup over the integration-step register.",
    "HourlySolverIntegrationStep",
    "tests/test_hourly_solver_integration_plan.py::test_get_hourly_solver_integration_step",
    "get_hourly_solver_integration_step('HIS-02').clause_reference",
    "'6.5.6.1'",
)


def build_hourly_solver_module_dependency_graph() -> dict[str, Any]:
    steps = list_hourly_solver_integration_steps()
    nodes = []
    edges = []
    for step in steps:
        nodes.append({"id": step.step_id, "title": step.title, "clause_reference": step.clause_reference})
        for dependency in step.depends_on:
            edges.append({"from": dependency, "to": step.step_id, "edge_type": "existing_helper_dependency"})
        for artifact in step.produced_artifacts:
            edges.append({"from": step.step_id, "to": artifact, "edge_type": "produces"})
    return {"audit_id": "ISO52016_PROC_6_5_DEPENDENCY_GRAPH", "nodes": nodes, "edges": edges}


build_hourly_solver_module_dependency_graph.__doc__ = _doc(
    "Build a compact dependency graph for the planned Clause 6.5 hourly solver integration.",
    "6.5",
    "Hourly solver integration dependency graph",
    "ISO52016_PROC_6_5_DEPENDENCY_GRAPH",
    "Graph = step nodes + helper-dependency edges + produced-artifact edges.",
    "dict[str, object]",
    "tests/test_hourly_solver_integration_plan.py::test_dependency_graph_contains_matrix_step",
    "build_hourly_solver_module_dependency_graph()['nodes'][1]['id']",
    "'HIS-02'",
)


def assess_hourly_solver_integration_readiness(available_artifacts: Sequence[str] | Mapping[str, bool] | None = None) -> dict[str, Any]:
    data = load_hourly_solver_integration_plan()
    available = _available_set(available_artifacts)
    required = set(str(item) for item in data["minimum_required_artifacts"])
    missing = sorted(required - available)
    step_status = []
    for step in list_hourly_solver_integration_steps():
        missing_for_step = sorted(set(step.required_artifacts) - available)
        step_status.append({
            "step_id": step.step_id,
            "clause_reference": step.clause_reference,
            "ready": len(missing_for_step) == 0,
            "missing_required_artifacts": missing_for_step,
            "blocker_if_missing": step.blocker_if_missing if missing_for_step else None,
        })
    return {
        "audit_id": "ISO52016_PROC_6_5_INTEGRATION_READINESS",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "clause": "6.5",
        "ready_for_full_hourly_solver_implementation": len(missing) == 0,
        "status": "ready_for_solver_implementation" if len(missing) == 0 else "integration_plan_only_not_full_solver",
        "available_artifacts": sorted(available),
        "missing_required_artifacts": missing,
        "step_status": step_status,
        "blocked_claims_until_solver_exists": data["blocked_claims_until_solver_exists"],
    }


assess_hourly_solver_integration_readiness.__doc__ = _doc(
    "Assess whether the required artifacts for implementing the full Clause 6.5 hourly solver are available.",
    "6.5",
    "Hourly solver integration readiness procedure",
    "ISO52016_PROC_6_5_INTEGRATION_READINESS",
    "ready = all minimum_required_artifacts are explicitly available; otherwise missing artifacts are listed.",
    "dict[str, object]",
    "tests/test_hourly_solver_integration_plan.py::test_readiness_reports_missing_matrix_assembler",
    "assess_hourly_solver_integration_readiness([])['ready_for_full_hourly_solver_implementation']",
    "False",
)


def summarize_hourly_solver_integration_plan_clause_6_5(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    data_in = dict(input_data or {})
    plan = load_hourly_solver_integration_plan()
    include_steps = bool(data_in.get("include_steps", True))
    include_dependency_graph = bool(data_in.get("include_dependency_graph", True))
    readiness = assess_hourly_solver_integration_readiness(data_in.get("available_artifacts", []))
    summary: dict[str, Any] = {
        "audit_id": "ISO52016_PROC_6_5_HOURLY_SOLVER_INTEGRATION_PLAN_SUMMARY",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "package_version": plan["package_version"],
        "clause": "6.5",
        "target_solver_scope": str(data_in.get("target_solver_scope", "future_full_single_zone_uncoupled_hourly_solver_first")),
        "purpose": plan["purpose"],
        "source_basis": plan["source_basis"],
        "existing_helper_artifacts_count": len(plan["existing_helper_artifacts"]),
        "minimum_required_artifacts": plan["minimum_required_artifacts"],
        "readiness": readiness,
        "release_gate": "no_full_solver_or_clause_7_2_validation_claim_until_all_required_artifacts_are_available",
    }
    if include_steps:
        summary["integration_steps"] = [step.__dict__ | {
            "depends_on": list(step.depends_on),
            "required_artifacts": list(step.required_artifacts),
            "produced_artifacts": list(step.produced_artifacts),
        } for step in list_hourly_solver_integration_steps()]
    if include_dependency_graph:
        summary["dependency_graph"] = build_hourly_solver_module_dependency_graph()
    return summary


summarize_hourly_solver_integration_plan_clause_6_5.__doc__ = _doc(
    "Summarize the controlled Clause 6.5 hourly solver integration plan and release blockers.",
    "6.5",
    "Hourly solver integration plan summary",
    "ISO52016_PROC_6_5_HOURLY_SOLVER_INTEGRATION_PLAN_SUMMARY",
    "Summary = source basis + existing helpers + readiness status + optional step list + optional dependency graph.",
    "dict[str, object]",
    "tests/test_hourly_solver_integration_plan.py::test_summary_keeps_solver_blocked_by_default",
    "summarize_hourly_solver_integration_plan_clause_6_5({'include_steps': False})['readiness']['status']",
    "'integration_plan_only_not_full_solver'",
)


def write_hourly_solver_integration_plan_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    output_path = Path(output_dir)
    output_path.mkdir(parents=True, exist_ok=True)
    data = dict(summary)
    json_path = output_path / f"{file_stem}.json"
    md_path = output_path / f"{file_stem}.md"
    json_path.write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")
    readiness = data.get("readiness", {}) if isinstance(data.get("readiness"), Mapping) else {}
    missing = readiness.get("missing_required_artifacts", []) if isinstance(readiness, Mapping) else []
    md_path.write_text(
        "# Clause 6.5 hourly solver integration plan\n\n"
        f"Package version: `{data.get('package_version')}`\n\n"
        f"Target solver scope: `{data.get('target_solver_scope')}`\n\n"
        f"Readiness status: `{readiness.get('status')}`\n\n"
        f"Missing required artifacts: `{', '.join(missing) if missing else 'none'}`\n\n"
        f"Release gate: `{data.get('release_gate')}`\n",
        encoding="utf-8",
    )
    return {"json_report_path": str(json_path), "markdown_report_path": str(md_path)}


write_hourly_solver_integration_plan_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for the Clause 6.5 hourly solver integration plan.",
    "6.5",
    "Hourly solver integration plan report output procedure",
    "ISO52016_PROC_6_5_WRITE_INTEGRATION_PLAN_REPORT",
    "Serialize integration-plan summary to JSON and write concise Markdown release-gate status.",
    "dict[str, str]",
    "tests/test_hourly_solver_integration_plan.py::test_write_hourly_solver_integration_plan_report_files",
    "write_hourly_solver_integration_plan_report_files({'package_version': 'v0.45', 'readiness': {'status': 'blocked'}}, '.', 'tmp')['json_report_path'].endswith('.json')",
    "True",
)
