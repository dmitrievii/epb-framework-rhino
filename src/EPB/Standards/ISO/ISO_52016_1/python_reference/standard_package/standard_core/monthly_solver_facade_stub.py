"""Facade stub for monthly contracts to the ISO 52016-1 Clause 6.6 helper chain."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any

from .monthly_preprocessor_contracts import (
    MonthlySolverInputContract,
    build_monthly_solver_input_contract_from_example_v0_95,
    validate_monthly_solver_input_contract_v0_95,
)

DATA_FILE_NAME = "monthly_preprocessor_contract_schemas_and_facade_stub_v095.json"


def _package_root() -> Path:
    return Path(__file__).resolve().parents[1]


def _load_json(path: Path) -> Any:
    return json.loads(path.read_text(encoding="utf-8"))


def prepare_monthly_solver_facade_stub_v0_95(contract: MonthlySolverInputContract | None = None) -> dict[str, Any]:
    """
    Summary:
        Prepare the v0.95 monthly solver facade stub from a typed monthly input contract.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6 monthly method
        Annex: E-G where monthly transparent and shading inputs are preprocessed upstream
        Equation/Table: Facade handoff plan, not a normative equation
        Audit ID: ISO52016_PROC_V095_MONTHLY_FACADE_STUB
        Normative status: software facade scaffold

    Parameters:
        contract:
            Type: MonthlySolverInputContract | None
            Unit: mixed explicit contract units
            Meaning: Optional typed monthly solver input contract; if None, the package example is assembled.
            Valid range: Structurally valid v0.95 monthly contract or None.
            Source: monthly preprocessor contract builder, adapter, or example file

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless plan with explicit source field names
        Meaning: Future solver-call plan and blocked numeric-execution status.

    Assumptions:
        - v0.95 is a facade stub only.
        - Existing monthly helpers remain available but are not called from raw contracts in this version.

    Sign convention:
        - The future binding must preserve Clause 6.6 signed heat-transfer terms and positive need outputs.

    Unit convention:
        - The plan keeps v0.95 contract field units and does not convert units.

    Applicability:
        - Use to check whether external monthly preprocessor adapters can assemble a future monthly solver call.

    Limitations:
        - Does not run monthly_input_builder.py, monthly_wrapper.py, or monthly_annual_loop.py.
        - Does not claim raw workbook input to Output_m validation.
        - Blocks months with long-unoccupied-period branch selectors.

    Raises:
        ValueError: If the contract is structurally invalid.

    Examples:
        >>> plan = prepare_monthly_solver_facade_stub_v0_95()
        >>> plan['status']
        'monthly_solver_facade_stub_ready_numeric_execution_blocked'

    Tests:
        Unit tests:
            - tests/test_monthly_preprocessor_contracts_and_facade_stub.py::test_facade_stub_returns_solver_call_plan
        Validation cases:
            - monthly_facade_stub_v0_95

    Implementation notes:
        - The next implementation step should replace the blocked status with a call to monthly_input_builder and monthly_annual_loop.
    """
    solver_input = contract or build_monthly_solver_input_contract_from_example_v0_95()
    validation = validate_monthly_solver_input_contract_v0_95(solver_input)
    return {
        "status": "monthly_solver_facade_stub_ready_numeric_execution_blocked",
        "case_id": solver_input.case_id,
        "zone_id": solver_input.zone_id,
        "validation_status": validation["status"],
        "numeric_execution_allowed": False,
        "blocked_reason": "v0.95_defines_monthly_contracts_and_facade_stub_only",
        "future_call_sequence": [
            "monthly_preprocessor_contracts.validate_monthly_solver_input_contract_v0_95",
            "monthly_contract_to_monthly_input_builder_mapping",
            "monthly_input_builder.build_annual_monthly_subresults_from_raw_zone_data",
            "monthly_annual_loop.run_monthly_annual_loop_6_6",
            "MonthlySolverResultContract assembly",
        ],
        "required_closure_before_numeric_execution": [
            "map monthly contracts to monthly_input_builder raw/preprocessed field names",
            "connect intermittency and long-unoccupied-period branch selection",
            "validate BEST600/BEST940 raw xlsm monthly input extraction to Output_m",
        ],
    }


def list_monthly_facade_stub_handoff_fields_v0_95() -> dict[str, list[str]]:
    """
    Summary:
        List v0.95 monthly facade-stub handoff fields by contract block.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6 monthly method input handoff
        Annex: E-G where transparent and shading preprocessor inputs feed monthly solar gains
        Equation/Table: Field handoff manifest, not a normative equation
        Audit ID: ISO52016_PROC_V095_MONTHLY_FACADE_HANDOFF_FIELDS
        Normative status: software interface metadata

    Parameters:
        None:
            Type: None
            Unit: not applicable
            Meaning: Function uses static package field metadata.
            Valid range: Not applicable.
            Source: package metadata

    Returns:
        Type: dict[str, list[str]]
        Unit: dimensionless field-name lists
        Meaning: Contract block names mapped to fields needed by the future monthly solver facade.

    Assumptions:
        - Field names match monthly_preprocessor_contracts.py dataclass attributes.

    Sign convention:
        - Sign convention is carried by the field names and parent contracts.

    Unit convention:
        - Units are encoded in field names.

    Applicability:
        - Use for external adapter generation and facade implementation planning.

    Limitations:
        - Does not include every optional Annex E/F/G product-property detail.

    Raises:
        None: This static helper raises no package-defined exceptions.

    Examples:
        >>> fields = list_monthly_facade_stub_handoff_fields_v0_95()
        >>> 'monthly_climate_and_solar' in fields
        True

    Tests:
        Unit tests:
            - tests/test_monthly_preprocessor_contracts_and_facade_stub.py::test_handoff_fields_include_monthly_ground
        Validation cases:
            - monthly_facade_stub_v0_95

    Implementation notes:
        - This static list is intentionally small and stable for adapter authors.
    """
    return {
        "monthly_climate_and_solar": [
            "month_durations_h",
            "monthly_external_air_temperature_c",
            "annual_external_air_temperature_c",
            "monthly_solar_irradiation_by_orientation_kwh_m2",
        ],
        "monthly_use_profile": [
            "calculation_temperature_heating_c",
            "calculation_temperature_cooling_c",
            "internal_heat_gains_heating_kwh",
            "internal_heat_gains_cooling_kwh",
            "ventilation_heat_transfer_heating_kwh",
            "ventilation_heat_transfer_cooling_kwh",
            "ventilation_heat_transfer_coefficient_heating_w_k",
            "ventilation_heat_transfer_coefficient_cooling_w_k",
        ],
        "monthly_element_thermal_properties": [
            "transmission_heat_transfer_heating_kwh",
            "transmission_heat_transfer_cooling_kwh",
            "transmission_coefficient_excluding_ground_heating_w_k",
            "transmission_coefficient_excluding_ground_cooling_w_k",
            "internal_effective_heat_capacity_j_k",
        ],
        "monthly_ground_boundary": [
            "heating_ground_heat_transfer_adjusted_w_k",
            "cooling_ground_heat_transfer_adjusted_w_k",
            "ground_heat_transfer_coefficient_w_k",
        ],
        "monthly_transparent_element_properties": [
            "solar_heat_gains_heating_kwh",
            "solar_heat_gains_cooling_kwh",
            "transparent_elements",
        ],
        "monthly_control": [
            "a_h_0",
            "tau_h_0_h",
            "a_c_0",
            "tau_c_0_h",
            "intermittent_cooling_reduction_factor",
            "operation_mode_by_month",
            "has_long_unoccupied_period_by_month",
        ],
    }


def summarize_monthly_solver_facade_stub_v0_95() -> dict[str, Any]:
    """
    Summary:
        Summarize the v0.95 monthly solver facade-stub readiness state.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6 monthly method
        Annex: E-G for monthly transparent and shading preprocessors
        Equation/Table: Facade readiness summary, not a normative equation
        Audit ID: ISO52016_PROC_V095_MONTHLY_FACADE_STUB_SUMMARY
        Normative status: software audit/reporting support

    Parameters:
        None:
            Type: None
            Unit: not applicable
            Meaning: Function assembles the package example and static handoff metadata.
            Valid range: Not applicable.
            Source: package data and example files

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless summary
        Meaning: Facade-stub status, handoff fields, and blocked numerical-execution claim gates.

    Assumptions:
        - v0.95 is the schema/facade-stub phase only.

    Sign convention:
        - Future solver execution must preserve positive monthly needs and signed heat-transfer terms.

    Unit convention:
        - Units remain explicit in field names and child contracts.

    Applicability:
        - Use in reports and integration planning.

    Limitations:
        - Does not call the monthly numerical helper chain.

    Raises:
        FileNotFoundError: If the package example is missing.
        ValueError: If the example contract is structurally invalid.

    Examples:
        >>> summary = summarize_monthly_solver_facade_stub_v0_95()
        >>> summary['claim_gates']['monthly_numeric_execution_claim_allowed']
        False

    Tests:
        Unit tests:
            - tests/test_monthly_preprocessor_contracts_and_facade_stub.py::test_facade_summary_blocks_numeric_claim
        Validation cases:
            - monthly_facade_stub_v0_95

    Implementation notes:
        - The function is separate from the contract schema report so adapters can inspect facade state directly.
    """
    return {
        "audit_id": "v0.95_monthly_solver_facade_stub",
        "package_version": "v0.95_monthly_preprocessor_contract_schemas_and_facade_stub",
        "status": "monthly_solver_facade_stub_available_numeric_execution_blocked",
        "facade_plan": prepare_monthly_solver_facade_stub_v0_95(),
        "handoff_fields": list_monthly_facade_stub_handoff_fields_v0_95(),
        "claim_gates": {
            "monthly_facade_stub_available": True,
            "monthly_contract_to_helper_binding_claim_allowed": False,
            "monthly_numeric_execution_claim_allowed": False,
            "raw_workbook_monthly_validation_claim_allowed": False,
        },
    }


def write_monthly_solver_facade_stub_report_files(reports_dir: str | Path | None = None) -> dict[str, Any]:
    """
    Summary:
        Write v0.95 monthly solver facade-stub JSON and Markdown reports.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6 monthly method and 7.1 reporting
        Annex: E-G where transparent and shading monthly input routes apply
        Equation/Table: Report writer, not a normative equation
        Audit ID: ISO52016_PROC_V095_MONTHLY_FACADE_STUB_REPORT_WRITER
        Normative status: software audit/reporting support

    Parameters:
        reports_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional output directory for report files.
            Valid range: Existing or creatable path or None.
            Source: caller

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless facade-stub summary
        Meaning: Summary object written to JSON and Markdown.

    Assumptions:
        - The caller has write permission to the report directory.

    Sign convention:
        - Not applicable to report writing.

    Unit convention:
        - Units remain documented in field names and metadata.

    Applicability:
        - Use from main.py and release package generation.

    Limitations:
        - Report generation does not execute the monthly numerical method.

    Raises:
        OSError: If reports cannot be written.
        FileNotFoundError: If example files are missing.

    Examples:
        >>> summary = write_monthly_solver_facade_stub_report_files()
        >>> summary['status']
        'monthly_solver_facade_stub_available_numeric_execution_blocked'

    Tests:
        Unit tests:
            - tests/test_monthly_preprocessor_contracts_and_facade_stub.py::test_facade_report_writer_creates_files
        Validation cases:
            - monthly_facade_stub_v0_95

    Implementation notes:
        - File names are stable and intentionally include v0_95.
    """
    summary = summarize_monthly_solver_facade_stub_v0_95()
    out_dir = Path(reports_dir) if reports_dir is not None else _package_root() / "reports"
    out_dir.mkdir(parents=True, exist_ok=True)
    (out_dir / "monthly_solver_facade_stub_v0_95.json").write_text(json.dumps(summary, indent=2, ensure_ascii=False), encoding="utf-8")
    lines = [
        "# v0.95 monthly solver facade stub",
        "",
        f"Status: `{summary['status']}`",
        "",
        "## Claim gates",
        "",
    ]
    for key, value in summary["claim_gates"].items():
        lines.append(f"- `{key}` = `{value}`")
    lines.extend(["", "## Future call sequence", ""])
    for item in summary["facade_plan"]["future_call_sequence"]:
        lines.append(f"- `{item}`")
    (out_dir / "monthly_solver_facade_stub_v0_95.md").write_text("\n".join(lines) + "\n", encoding="utf-8")
    return summary
