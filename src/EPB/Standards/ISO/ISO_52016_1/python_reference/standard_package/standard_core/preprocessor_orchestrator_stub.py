"""Preprocessor contract examples and orchestrator stub for ISO 52016-1 v0.92."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any

from .preprocessor_contracts import (
    AdaptiveStateContract,
    ElementThermalPropertiesContract,
    GroundBoundaryContract,
    HourlyClimateAndSolarContract,
    PreprocessorTraceabilityReference,
    SolverInputContract,
    SolverSettingsContract,
    TransparentElementContract,
    UseProfileContract,
    load_preprocessor_contract_schema_hardening_v0_91,
)

DATA_FILE_NAME = "preprocessor_orchestrator_stub_v092.json"
MINIMAL_EXAMPLE_FILE_NAME = "preprocessor_contract_orchestrator_minimal_2h.json"


def _package_root() -> Path:
    return Path(__file__).resolve().parents[1]


def _load_json(path: Path) -> Any:
    return json.loads(path.read_text(encoding="utf-8"))


def _traceability_from_mapping(raw: dict[str, Any]) -> PreprocessorTraceabilityReference:
    return PreprocessorTraceabilityReference(
        source_package=str(raw["source_package"]),
        source_standard=str(raw["source_standard"]),
        source_version=str(raw["source_version"]),
        validation_status=str(raw["validation_status"]),
        audit_reference=str(raw["audit_reference"]),
        notes=str(raw.get("notes", "")),
    )


def _tuple(values: list[Any] | tuple[Any, ...]) -> tuple[float, ...]:
    return tuple(float(value) for value in values)


def _tuple_int(values: list[Any] | tuple[Any, ...]) -> tuple[int, ...]:
    return tuple(int(value) for value in values)


def load_preprocessor_orchestrator_stub_v0_92(data_dir: str | Path | None = None) -> dict[str, Any]:
    """
    Summary:
        Load the v0.92 preprocessor examples and ISO 52016-1 hourly-solver orchestrator stub metadata.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3 input data, 6.5 hourly method, 7.1 calculation reporting
        Annex: E-G where transparent and adaptive contract handoffs apply
        Equation/Table: Interface/orchestration metadata, not a normative thermal equation
        Audit ID: ISO52016_PROC_V092_ORCHESTRATOR_STUB_DATA
        Normative status: software integration scaffold

    Parameters:
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional directory containing the v0.92 data file.
            Valid range: Existing package data directory or None.
            Source: caller

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless metadata with explicit field units in nested contracts
        Meaning: Orchestrator steps, example files, claim gates, quality gates, and handoff order.

    Assumptions:
        - ISO 52016-1 remains the hourly zone solver.
        - External standard packages are preprocessors and provide explicit contract blocks.
        - The data file is package metadata and does not replace external package validation.

    Sign convention:
        - Sign conventions are inherited from the v0.91 contract block manifest.

    Unit convention:
        - Units are explicit in schema field names and v0.91 contract metadata.

    Applicability:
        - Use before connecting validated ISO 52010-1, ISO 6946, ISO 13786, ISO 13370, ISO 10077, ISO 52022, ISO 52016-3, EN 16798-1, or ISO 13789 packages.

    Limitations:
        - Does not execute the numerical hourly thermal solver.
        - Does not validate external preprocessor output numerically.
        - Does not complete pending BEST640 or BEST900 Clause 7.2 validation.

    Raises:
        FileNotFoundError: If the data file is missing.
        json.JSONDecodeError: If the data file is malformed.

    Examples:
        >>> data = load_preprocessor_orchestrator_stub_v0_92()
        >>> data['claim_gates']['orchestrator_stub_available']
        True

    Tests:
        Unit tests:
            - tests/test_preprocessor_orchestrator_stub.py::test_v092_dataset_loads
        Validation cases:
            - preprocessor_orchestrator_stub_v0_92

    Implementation notes:
        - The loader is dependency-free and intentionally does not import external packages.
    """
    if data_dir is None:
        data_path = _package_root() / "data" / DATA_FILE_NAME
    else:
        data_path = Path(data_dir) / DATA_FILE_NAME
    return _load_json(data_path)


def load_orchestrator_minimal_example_v0_92(package_root: str | Path | None = None) -> dict[str, Any]:
    """
    Summary:
        Load the v0.92 minimal explicit-array orchestrator example.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3 input data and 6.5 hourly solver input preparation
        Annex: E-G where optional transparent/adaptive blocks are included
        Equation/Table: Example bundle, not a normative thermal equation
        Audit ID: ISO52016_PROC_V092_LOAD_MINIMAL_EXAMPLE
        Normative status: software example loader

    Parameters:
        package_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional package root containing the examples directory.
            Valid range: Existing package root or None.
            Source: caller

    Returns:
        Type: dict[str, Any]
        Unit: mixed explicit contract units
        Meaning: Full contract bundle for the minimal v0.92 orchestrator smoke example.

    Assumptions:
        - The example is intentionally short and is not a physical validation case.
        - Arrays are explicit so the orchestrator can test time-axis consistency.

    Sign convention:
        - Heating/cooling load sign is not generated by this example.

    Unit convention:
        - Hourly temperatures use °C, gains use W, ventilation uses m³/s, and solar irradiance uses W/m².

    Applicability:
        - Use as a smoke example for assembling SolverInputContract objects.

    Limitations:
        - Does not represent BESTEST or a real building.
        - Does not execute the thermal solver.

    Raises:
        FileNotFoundError: If the example file is missing.
        json.JSONDecodeError: If the example file is malformed.

    Examples:
        >>> example = load_orchestrator_minimal_example_v0_92()
        >>> example['case_id']
        'preprocessor_contract_orchestrator_minimal_2h_v092'

    Tests:
        Unit tests:
            - tests/test_preprocessor_orchestrator_stub.py::test_minimal_orchestrator_example_loads
        Validation cases:
            - orchestrator_minimal_2h_v0_92

    Implementation notes:
        - This loader is separate from the v0.91 schema-hardening example to keep v0.92 orchestration evidence explicit.
    """
    root = Path(package_root) if package_root is not None else _package_root()
    return _load_json(root / "examples" / MINIMAL_EXAMPLE_FILE_NAME)


def build_solver_input_contract_from_example_v0_92(example: dict[str, Any] | None = None) -> SolverInputContract:
    """
    Summary:
        Convert the v0.92 minimal contract bundle into stable public API dataclasses.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3 input data and 6.5 hourly method input organization
        Annex: E-G for optional transparent and adaptive contract blocks
        Equation/Table: SolverInputContract assembly, not a normative thermal equation
        Audit ID: ISO52016_PROC_V092_SOLVER_INPUT_CONTRACT_ASSEMBLY
        Normative status: software API assembly scaffold

    Parameters:
        example:
            Type: dict[str, Any] | None
            Unit: mixed explicit contract units
            Meaning: Optional loaded v0.92 minimal contract example; if None, the package example is loaded.
            Valid range: Dictionary containing required v0.91/v0.92 contract blocks or None.
            Source: caller or package example file

    Returns:
        Type: standard_core.preprocessor_contracts.SolverInputContract
        Unit: mixed explicit contract units
        Meaning: Stable ISO 52016-1 solver input object ready for future solver-facade binding.

    Assumptions:
        - The source example has already been produced by validated or pending-validated preprocessors.
        - Tuple conversion is sufficient for immutable API transfer.

    Sign convention:
        - No load sign is created here; input contracts retain their own sign metadata.

    Unit convention:
        - The conversion preserves units from field names without automatic conversion.

    Applicability:
        - Use as the first high-level input assembly path for modular package integration.

    Limitations:
        - Does not solve the ISO 52016-1 hourly balance.
        - Does not perform full JSON Schema validation.

    Raises:
        KeyError: If a required example block or field is missing.
        TypeError: If fields cannot be converted to expected tuple/dataclass structures.

    Examples:
        >>> contract = build_solver_input_contract_from_example_v0_92()
        >>> contract.settings.calculation_method
        'hourly_zone_solver'

    Tests:
        Unit tests:
            - tests/test_preprocessor_orchestrator_stub.py::test_solver_input_contract_assembly
        Validation cases:
            - solver_input_contract_assembly_v0_92

    Implementation notes:
        - This is deliberately thin; numerical validation remains in solver-specific tests.
    """
    raw = example if example is not None else load_orchestrator_minimal_example_v0_92()
    clim = raw["hourly_climate_and_solar"]
    profile = raw["use_profile"]
    opaque = raw["element_thermal_properties"]
    ground = raw["ground_boundary"]
    transparent = raw["transparent_element_properties"]
    adaptive = raw["adaptive_state"]
    settings = raw["solver_settings"]

    return SolverInputContract(
        settings=SolverSettingsContract(
            contract_id=settings["contract_id"],
            calculation_method=settings["calculation_method"],
            initialization_hours=int(settings["initialization_hours"]),
            annual_hours=int(settings["annual_hours"]),
            time_step_hours=float(settings["time_step_hours"]),
            traceability=_traceability_from_mapping(settings["traceability"]),
        ),
        climate_and_solar=HourlyClimateAndSolarContract(
            contract_id=clim["contract_id"],
            source_standard=clim["source_standard"],
            total_hours=int(clim["time_axis"]["total_hours"]),
            outdoor_air_temperature_c=_tuple(clim["outdoor_air_temperature_c"]),
            solar_irradiance_by_orientation_w_m2={key: _tuple(value) for key, value in clim["solar_irradiance_by_orientation_w_m2"].items()},
            traceability=_traceability_from_mapping(clim["traceability"]),
        ),
        use_profile=UseProfileContract(
            contract_id=profile["contract_id"],
            source_standard=profile["source_standard"],
            total_hours=int(profile["time_axis"]["total_hours"]),
            heating_setpoint_c=_tuple(profile["heating_setpoint_c"]),
            cooling_setpoint_c=_tuple(profile["cooling_setpoint_c"]),
            internal_gains_w=_tuple(profile["internal_gains_w"]),
            ventilation_airflow_m3_s=_tuple(profile["ventilation_airflow_m3_s"]),
            traceability=_traceability_from_mapping(profile["traceability"]),
        ),
        element_thermal_properties=ElementThermalPropertiesContract(
            contract_id=opaque["contract_id"],
            source_standard=opaque["source_standard"],
            elements=tuple(dict(item) for item in opaque["elements"]),
            traceability=_traceability_from_mapping(opaque["traceability"]),
        ),
        transparent_element_properties=TransparentElementContract(
            contract_id=transparent["contract_id"],
            source_standard=transparent["source_standard"],
            transparent_elements=tuple(dict(item) for item in transparent["transparent_elements"]),
            traceability=_traceability_from_mapping(transparent["traceability"]),
        ),
        ground_boundary=GroundBoundaryContract(
            contract_id=ground["contract_id"],
            source_standard=ground["source_standard"],
            ground_elements=tuple(dict(item) for item in ground["ground_elements"]),
            traceability=_traceability_from_mapping(ground["traceability"]),
        ),
        adaptive_state=AdaptiveStateContract(
            contract_id=adaptive["contract_id"],
            source_standard=adaptive["source_standard"],
            total_hours=int(adaptive["time_axis"]["total_hours"]),
            state_by_element={key: _tuple_int(value) for key, value in adaptive["state_by_element"].items()},
            traceability=_traceability_from_mapping(adaptive["traceability"]),
        ),
    )


def validate_orchestrator_contract_bundle_v0_92(example: dict[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Validate the v0.92 orchestrator contract bundle with dependency-free consistency checks.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3 input data, 6.5 hourly method, 7.1 traceable reporting
        Annex: E-G where transparent and adaptive elements are included
        Equation/Table: Orchestrator quality gate, not a normative thermal equation
        Audit ID: ISO52016_PROC_V092_ORCHESTRATOR_CONTRACT_VALIDATION
        Normative status: software quality gate

    Parameters:
        example:
            Type: dict[str, Any] | None
            Unit: mixed explicit contract units
            Meaning: Optional contract bundle; if None, the package minimal example is loaded.
            Valid range: Dictionary with v0.92 contract blocks or None.
            Source: caller or package example file

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless validation status and failure list
        Meaning: Whether traceability, time-axis lengths, orientation references, and required blocks pass.

    Assumptions:
        - Lightweight checks are sufficient for orchestration smoke tests.
        - Full JSON Schema validation and external numerical validation remain separate steps.

    Sign convention:
        - The check confirms explicit contract blocks but does not create signed loads.

    Unit convention:
        - The check assumes units declared by field names are already in SI-derived units required by v0.91 schemas.

    Applicability:
        - Use before handing a contract bundle to the future numerical solver facade.

    Limitations:
        - Does not validate physical plausibility beyond basic non-negativity and length checks.
        - Does not execute any thermal balance equation.

    Raises:
        FileNotFoundError: If the default example cannot be loaded.
        json.JSONDecodeError: If the default example file is malformed.

    Examples:
        >>> result = validate_orchestrator_contract_bundle_v0_92()
        >>> result['passed']
        True

    Tests:
        Unit tests:
            - tests/test_preprocessor_orchestrator_stub.py::test_orchestrator_contract_bundle_validation_passes
        Validation cases:
            - orchestrator_contract_bundle_v0_92

    Implementation notes:
        - Orientation references are checked against available solar vector keys.
    """
    raw = example if example is not None else load_orchestrator_minimal_example_v0_92()
    failures: list[str] = []
    manifest = load_preprocessor_contract_schema_hardening_v0_91()
    required_blocks = [block["contract_block"] for block in manifest["contract_blocks"] if block["contract_block"] != "solver_result"]
    for block in required_blocks:
        if block not in raw:
            failures.append(f"{block}:missing")
            continue
        trace = raw[block].get("traceability")
        if not isinstance(trace, dict) or not trace.get("audit_reference"):
            failures.append(f"{block}:missing_traceability")

    hourly_blocks = ["hourly_climate_and_solar", "use_profile", "adaptive_state"]
    totals: dict[str, int] = {}
    for block in hourly_blocks:
        if block in raw:
            totals[block] = int(raw[block]["time_axis"]["total_hours"])
    if len(set(totals.values())) != 1:
        failures.append(f"time_axis_mismatch:{totals}")

    clim = raw.get("hourly_climate_and_solar", {})
    total_hours = int(clim.get("time_axis", {}).get("total_hours", 0))
    if len(clim.get("outdoor_air_temperature_c", [])) != total_hours:
        failures.append("hourly_climate_and_solar:outdoor_temperature_length_mismatch")
    for orientation, values in clim.get("solar_irradiance_by_orientation_w_m2", {}).items():
        if len(values) != total_hours:
            failures.append(f"solar:{orientation}:length_mismatch")
        if any(float(value) < 0 for value in values):
            failures.append(f"solar:{orientation}:negative_value")

    solar_orientations = set(clim.get("solar_irradiance_by_orientation_w_m2", {}))
    for item in raw.get("element_thermal_properties", {}).get("elements", []):
        orientation = item.get("orientation_id")
        if orientation and orientation not in solar_orientations:
            failures.append(f"opaque_element:{item.get('element_id')}:missing_solar_orientation:{orientation}")
    for item in raw.get("transparent_element_properties", {}).get("transparent_elements", []):
        orientation = item.get("orientation_id")
        if orientation and orientation not in solar_orientations:
            failures.append(f"transparent_element:{item.get('element_id')}:missing_solar_orientation:{orientation}")

    profile = raw.get("use_profile", {})
    for key in ["heating_setpoint_c", "cooling_setpoint_c", "internal_gains_w", "ventilation_airflow_m3_s"]:
        if len(profile.get(key, [])) != total_hours:
            failures.append(f"use_profile:{key}:length_mismatch")
    if any(float(value) < 0 for value in profile.get("ventilation_airflow_m3_s", [])):
        failures.append("use_profile:negative_ventilation")

    return {
        "passed": not failures,
        "failures": failures,
        "required_blocks_checked": len(required_blocks),
        "hourly_time_axis_total_hours": total_hours,
        "solar_orientations": sorted(solar_orientations),
    }


def run_iso52016_hourly_solver_orchestrator_stub_v0_92(example: dict[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Run the v0.92 ISO 52016-1 hourly solver orchestrator stub without numerical thermal execution.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5 hourly method input routing and 7.1 report preparation
        Annex: E-G for optional transparent and adaptive handoff blocks
        Equation/Table: Solver-call plan, not a normative thermal equation
        Audit ID: ISO52016_PROC_V092_ORCHESTRATOR_STUB_RUN
        Normative status: software orchestration scaffold

    Parameters:
        example:
            Type: dict[str, Any] | None
            Unit: mixed explicit contract units
            Meaning: Optional contract bundle; if None, the package minimal example is loaded.
            Valid range: Dictionary with v0.92 contract blocks or None.
            Source: caller or package example file

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless orchestration status and solver-call plan
        Meaning: Validation status, assembled contract metadata, and future solver-facade call target.

    Assumptions:
        - The current version intentionally stops before numerical solver execution.
        - Solver contracts are the stable interface for future package integration.

    Sign convention:
        - No signed heating/cooling result is produced by the stub.

    Unit convention:
        - The future solver facade must receive units already converted to the v0.91 contract units.

    Applicability:
        - Use to test orchestration wiring before importing external validated packages.

    Limitations:
        - Does not produce `Output_t` or energy needs.
        - Does not prove external package runtime integration.
        - Does not execute Excel or VBA.

    Raises:
        ValueError: If the contract bundle fails lightweight orchestration validation.
        KeyError: If required contract fields are missing during dataclass assembly.

    Examples:
        >>> result = run_iso52016_hourly_solver_orchestrator_stub_v0_92()
        >>> result['solver_execution_status']
        'not_executed_stub_only'

    Tests:
        Unit tests:
            - tests/test_preprocessor_orchestrator_stub.py::test_orchestrator_stub_run_returns_call_plan
        Validation cases:
            - orchestrator_stub_run_v0_92

    Implementation notes:
        - This function is the planned seam for v0.93 solver-facade binding.
    """
    raw = example if example is not None else load_orchestrator_minimal_example_v0_92()
    validation = validate_orchestrator_contract_bundle_v0_92(raw)
    if not validation["passed"]:
        raise ValueError("orchestrator contract bundle failed validation: " + "; ".join(validation["failures"]))
    contract = build_solver_input_contract_from_example_v0_92(raw)
    return {
        "audit_id": "v0.92_preprocessor_contract_examples_and_orchestrator_stub_for_iso52016_hourly_solver",
        "case_id": raw.get("case_id"),
        "validation_passed": validation["passed"],
        "solver_execution_status": "not_executed_stub_only",
        "future_solver_facade": "future_execute_iso52016_hourly_zone_solver_from_contract",
        "assembled_contract_type": type(contract).__name__,
        "total_hours": contract.climate_and_solar.total_hours,
        "calculation_method": contract.settings.calculation_method,
        "contract_ids": {
            "settings": contract.settings.contract_id,
            "climate_and_solar": contract.climate_and_solar.contract_id,
            "use_profile": contract.use_profile.contract_id,
            "element_thermal_properties": contract.element_thermal_properties.contract_id,
            "ground_boundary": contract.ground_boundary.contract_id if contract.ground_boundary else None,
            "transparent_element_properties": contract.transparent_element_properties.contract_id if contract.transparent_element_properties else None,
            "adaptive_state": contract.adaptive_state.contract_id if contract.adaptive_state else None,
        },
        "claim_gates": load_preprocessor_orchestrator_stub_v0_92()["claim_gates"],
    }


def summarize_preprocessor_orchestrator_stub_v0_92(data_dir: str | Path | None = None) -> dict[str, Any]:
    """
    Summary:
        Summarize the v0.92 preprocessor examples and orchestrator-stub release status.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3 input contracts, 6.5 hourly method, 7.1 reporting
        Annex: E-G interface coverage
        Equation/Table: Summary, not a normative thermal equation
        Audit ID: ISO52016_PROC_V092_ORCHESTRATOR_SUMMARY
        Normative status: software audit summary

    Parameters:
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional data directory override.
            Valid range: Existing package data directory or None.
            Source: caller

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless summary counts and booleans
        Meaning: Compact summary for release notes and final audit integration.

    Assumptions:
        - The v0.92 data file is the source of truth for example and claim-gate status.

    Sign convention:
        - Summary reports whether contract examples retain sign-convention metadata indirectly through v0.91 blocks.

    Unit convention:
        - Summary reports metadata counts; units remain in contract schemas and examples.

    Applicability:
        - Use in `main.py`, release notes, and final audit reporting.

    Limitations:
        - Does not execute numerical solver validation.
        - Does not import external validated packages.

    Raises:
        FileNotFoundError: If the data file is missing.
        json.JSONDecodeError: If the data file is malformed.

    Examples:
        >>> summary = summarize_preprocessor_orchestrator_stub_v0_92()
        >>> summary['example_files_total']
        3

    Tests:
        Unit tests:
            - tests/test_preprocessor_orchestrator_stub.py::test_v092_summary_has_conservative_claims
        Validation cases:
            - orchestrator_summary_v0_92

    Implementation notes:
        - The stub run result is included to detect interface drift.
    """
    data = load_preprocessor_orchestrator_stub_v0_92(data_dir)
    stub_result = run_iso52016_hourly_solver_orchestrator_stub_v0_92()
    return {
        "audit_id": data["audit_id"],
        "headline_conclusion": data["headline_conclusion"],
        "example_files_total": len(data["example_files"]),
        "contract_blocks_reused_total": len(data["contract_blocks_reused"]),
        "orchestrator_steps_total": len(data["orchestrator_stub"]["steps"]),
        "orchestrator_stub_available": data["claim_gates"]["orchestrator_stub_available"],
        "solver_input_contract_assembly_allowed": data["claim_gates"]["solver_input_contract_assembly_allowed"],
        "hourly_solver_numerical_execution_claim_allowed": data["claim_gates"]["hourly_solver_numerical_execution_claim_allowed"],
        "external_package_runtime_integration_claim_allowed": data["claim_gates"]["external_package_runtime_integration_claim_allowed"],
        "stub_solver_execution_status": stub_result["solver_execution_status"],
        "next_recommended_step": data["next_recommended_step"],
    }


def write_preprocessor_orchestrator_stub_report_files(
    output_dir: str | Path,
    data_dir: str | Path | None = None,
) -> dict[str, str]:
    """
    Summary:
        Write v0.92 preprocessor example and orchestrator-stub reports to JSON and Markdown.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 calculation reporting support and modular interface documentation
        Annex: E-G interface coverage where transparent/adaptive blocks apply
        Equation/Table: Report writer, not a normative thermal equation
        Audit ID: ISO52016_PROC_V092_ORCHESTRATOR_REPORT_WRITER
        Normative status: software report writer

    Parameters:
        output_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Directory where JSON and Markdown report files are written.
            Valid range: Writable directory path.
            Source: caller
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional package data directory override.
            Valid range: Existing directory or None.
            Source: caller

    Returns:
        Type: dict[str, str]
        Unit: filesystem paths
        Meaning: Paths to generated JSON and Markdown report files.

    Assumptions:
        - The output directory is writable.
        - The v0.92 data file and minimal example are valid.

    Sign convention:
        - The report states that no signed load output is produced by the stub.

    Unit convention:
        - The report records that unit conversion must occur before external preprocessor handoff.

    Applicability:
        - Use for release artifacts and integration planning.

    Limitations:
        - Does not write numerical validation reports.
        - Does not execute the ISO 52016-1 thermal solver.

    Raises:
        FileNotFoundError: If the dataset or example is missing.
        json.JSONDecodeError: If source JSON files are malformed.
        OSError: If output files cannot be written.

    Examples:
        >>> import tempfile
        >>> paths = write_preprocessor_orchestrator_stub_report_files(tempfile.mkdtemp())
        >>> sorted(paths)
        ['json', 'md']

    Tests:
        Unit tests:
            - tests/test_preprocessor_orchestrator_stub.py::test_report_writer_creates_v092_files
        Validation cases:
            - orchestrator_report_writer_v0_92

    Implementation notes:
        - Markdown output is intentionally concise and claim-gated.
    """
    data = load_preprocessor_orchestrator_stub_v0_92(data_dir)
    summary = summarize_preprocessor_orchestrator_stub_v0_92(data_dir)
    stub_result = run_iso52016_hourly_solver_orchestrator_stub_v0_92()
    out = Path(output_dir)
    out.mkdir(parents=True, exist_ok=True)
    json_path = out / "preprocessor_orchestrator_stub_v0_92.json"
    md_path = out / "preprocessor_orchestrator_stub_v0_92.md"
    json_payload = {"data": data, "summary": summary, "stub_result": stub_result}
    json_path.write_text(json.dumps(json_payload, indent=2, ensure_ascii=False), encoding="utf-8")
    lines = [
        "# v0.92 preprocessor contract examples and orchestrator stub",
        "",
        "## Headline conclusion",
        data["headline_conclusion"],
        "",
        "## Example files",
    ]
    for example in data["example_files"]:
        lines.append(f"- `{example['path']}` — {example['purpose']} ({example['validation_scope']})")
    lines.extend([
        "",
        "## Orchestrator stub",
        f"- Module: `{data['orchestrator_stub']['module']}`",
        f"- Entrypoint: `{data['orchestrator_stub']['entrypoint']}`",
        f"- Actual solver execution performed: `{data['orchestrator_stub']['actual_solver_execution_performed']}`",
        "",
        "## Steps",
    ])
    for index, step in enumerate(data["orchestrator_stub"]["steps"], start=1):
        lines.append(f"{index}. `{step}`")
    lines.extend([
        "",
        "## Stub run result",
        f"- Validation passed: `{stub_result['validation_passed']}`",
        f"- Solver execution status: `{stub_result['solver_execution_status']}`",
        f"- Assembled contract type: `{stub_result['assembled_contract_type']}`",
        f"- Total hours: `{stub_result['total_hours']}`",
        "",
        "## Claim gates",
    ])
    for key, value in data["claim_gates"].items():
        lines.append(f"- `{key}`: `{value}`")
    lines.extend([
        "",
        "## Next step",
        f"`{data['next_recommended_step']}`",
        "",
    ])
    md_path.write_text("\n".join(lines), encoding="utf-8")
    return {"json": str(json_path), "md": str(md_path)}
