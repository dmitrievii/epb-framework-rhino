"""Monthly preprocessor orchestrator and contract-to-helper binding for ISO 52016-1 v0.96."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any

from .monthly_annual_loop import run_monthly_annual_loop_6_6
from .monthly_preprocessor_contracts import (
    MonthlySolverInputContract,
    MonthlySolverResultContract,
    build_monthly_solver_input_contract_from_example_v0_95,
    validate_monthly_solver_input_contract_v0_95,
)
from .preprocessor_contracts import PreprocessorTraceabilityReference

DATA_FILE_NAME = "monthly_preprocessor_orchestrator_and_contract_to_helper_binding_v096.json"
MONTH_COUNT = 12


def _package_root() -> Path:
    return Path(__file__).resolve().parents[1]


def _load_json(path: Path) -> Any:
    return json.loads(path.read_text(encoding="utf-8"))


def _as_12(values: tuple[float, ...], name: str) -> tuple[float, ...]:
    if len(values) != MONTH_COUNT:
        raise ValueError(f"{name} must contain exactly 12 monthly values")
    return values


def _month_value(values: tuple[float, ...], month_index: int, name: str) -> float:
    _as_12(values, name)
    return float(values[month_index - 1])


def load_monthly_preprocessor_orchestrator_binding_v0_96(data_dir: str | Path | None = None) -> dict[str, Any]:
    """
    Summary:
        Load v0.96 monthly preprocessor-orchestrator and contract-to-helper binding metadata.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6 monthly method and 7.1 reporting interface
        Annex: E-G where monthly transparent, shading, and dynamic-property inputs are supplied upstream
        Equation/Table: Metadata loader, not a normative equation
        Audit ID: ISO52016_PROC_V096_MONTHLY_ORCHESTRATOR_DATA
        Normative status: software integration metadata

    Parameters:
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional directory containing the v0.96 data file.
            Valid range: Existing package data directory or None.
            Source: caller or package default

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless metadata
        Meaning: v0.96 monthly orchestrator status, binding sequence, claim gates, and remaining blockers.

    Assumptions:
        - The data file was generated with the package and is not a replacement for calculation evidence.
        - Monthly external preprocessor results are represented through the v0.95 contract dataclasses.

    Sign convention:
        - The metadata records positive monthly need outputs and explicit monthly heat-transfer inputs.

    Unit convention:
        - Metadata is dimensionless; field names preserve kWh, W/K, J/K, h, and °C units.

    Applicability:
        - Use for package audits, integration checks, and external monthly adapter handoff planning.

    Limitations:
        - Loading metadata does not execute the monthly numerical chain.
        - The metadata does not validate raw workbook extraction.

    Raises:
        FileNotFoundError: If the data file is missing.
        json.JSONDecodeError: If the data file is malformed.

    Examples:
        >>> data = load_monthly_preprocessor_orchestrator_binding_v0_96()
        >>> data['claim_gates']['monthly_contract_to_helper_binding_available']
        True

    Tests:
        Unit tests:
            - tests/test_monthly_preprocessor_orchestrator.py::test_v096_metadata_loads
        Validation cases:
            - monthly_orchestrator_binding_v0_96

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    data_path = (Path(data_dir) if data_dir is not None else _package_root() / "data") / DATA_FILE_NAME
    return _load_json(data_path)


def validate_monthly_contract_for_helper_binding_v0_96(contract: MonthlySolverInputContract) -> dict[str, Any]:
    """
    Summary:
        Validate that a monthly solver input contract can be bound to the existing Clause 6.6 annual helper chain.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6 monthly method input preconditions
        Annex: E-G where external transparent and shading preprocessors supply already aggregated values
        Equation/Table: Quality gate, not a normative equation
        Audit ID: ISO52016_PROC_V096_MONTHLY_BINDING_VALIDATION
        Normative status: software quality gate

    Parameters:
        contract:
            Type: standard_core.monthly_preprocessor_contracts.MonthlySolverInputContract
            Unit: mixed explicit contract units
            Meaning: Monthly preprocessor contract bundle assembled from external package outputs.
            Valid range: Twelve-month contract with no long-unoccupied-period branch selected in v0.96.
            Source: monthly_preprocessor_contracts.py or external adapter layer

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless validation report
        Meaning: Readiness status and reason if the contract is blocked.

    Assumptions:
        - The contract fields are already unit-normalized by their source preprocessors.
        - v0.96 binds only the no-long-unoccupied-period helper route.

    Sign convention:
        - Monthly heat-transfer and gain values are transferred without sign inversion.
        - Positive heating and cooling needs are produced by the existing monthly helper chain.

    Unit convention:
        - The validation checks array lengths and branch selectors, not dimensional analysis.

    Applicability:
        - Use immediately before monthly_contract_to_integrated_monthly_cases_v0_96.

    Limitations:
        - Long-unoccupied-period branch execution remains blocked.
        - Raw workbook sheets are not parsed by this function.

    Raises:
        ValueError: If the contract is structurally invalid for monthly binding.

    Examples:
        >>> c = build_monthly_solver_input_contract_from_example_v0_95()
        >>> validate_monthly_contract_for_helper_binding_v0_96(c)['numeric_execution_allowed']
        True

    Tests:
        Unit tests:
            - tests/test_monthly_preprocessor_orchestrator.py::test_v096_binding_validation_allows_example
        Validation cases:
            - monthly_orchestrator_binding_v0_96

    Implementation notes:
        - This function intentionally upgrades the v0.95 facade-stub structural validation into a v0.96 numerical-binding gate only for supported operation modes.
    """
    base_validation = validate_monthly_solver_input_contract_v0_95(contract)
    if contract.zone_id == "":
        raise ValueError("contract.zone_id must be non-empty")
    if any(contract.control.has_long_unoccupied_period_by_month):
        return {
            "status": "monthly_contract_structurally_ready_but_long_unoccupied_period_blocked_v0_96",
            "zone_id": contract.zone_id,
            "month_count": MONTH_COUNT,
            "numeric_execution_allowed": False,
            "blocked_reason": "long_unoccupied_period_branch_not_bound_to_monthly_helper_chain_in_v0_96",
            "base_validation_status": base_validation["status"],
        }
    for block_name, block in {
        "climate_and_solar": contract.climate_and_solar,
        "use_profile": contract.use_profile,
        "element_thermal_properties": contract.element_thermal_properties,
        "ground_boundary": contract.ground_boundary,
        "transparent_element_properties": contract.transparent_element_properties,
        "control": contract.control,
    }.items():
        if getattr(block, "month_count") != MONTH_COUNT:
            raise ValueError(f"{block_name}.month_count must be 12")
    _as_12(contract.climate_and_solar.month_durations_h, "month_durations_h")
    return {
        "status": "monthly_contract_ready_for_v0_96_contract_to_helper_binding",
        "zone_id": contract.zone_id,
        "month_count": MONTH_COUNT,
        "numeric_execution_allowed": True,
        "blocked_reason": None,
        "base_validation_status": base_validation["status"],
    }


def monthly_contract_to_integrated_monthly_cases_v0_96(contract: MonthlySolverInputContract) -> list[dict[str, Any]]:
    """
    Summary:
        Convert a monthly preprocessor contract bundle into twelve integrated monthly helper-case mappings.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.4 to 6.6.11 monthly helper chain
        Annex: E-G where solar, transparent-element, and dynamic-state preprocessors supply monthly gains upstream
        Equation/Table: Contract-to-helper mapping, not a new normative equation
        Audit ID: ISO52016_PROC_V096_MONTHLY_CONTRACT_TO_HELPER_CASES
        Normative status: software binding wrapper

    Parameters:
        contract:
            Type: standard_core.monthly_preprocessor_contracts.MonthlySolverInputContract
            Unit: mixed explicit units
            Meaning: Monthly contract bundle with preprocessed climate, use profile, envelope, ground, transparent-element, and control blocks.
            Valid range: Twelve months; no long-unoccupied-period branch in v0.96.
            Source: external monthly preprocessor adapters or package example

    Returns:
        Type: list[dict[str, Any]]
        Unit: mixed explicit units
        Meaning: Twelve mappings accepted by run_monthly_annual_loop_6_6 and run_monthly_integrated_precheck_6_6.

    Assumptions:
        - Transmission, ventilation, internal gains, solar gains, heat capacity, and ground-adjusted coefficients are already preprocessed by upstream packages.
        - v0.96 binds directly to the integrated monthly wrapper subresult interface rather than deriving raw element/airflow/window records.

    Sign convention:
        - Values are transferred from contracts to helper fields without sign inversion.
        - Positive monthly need outputs are calculated by the helper chain.

    Unit convention:
        - Energy fields are kWh, coefficients are W/K, heat capacity is J/K, durations are h, and temperatures are °C.

    Applicability:
        - Applies to contract bundles that contain already aggregated monthly terms for one zone.

    Limitations:
        - Does not execute the raw monthly_input_builder element/airflow/window derivation path.
        - Does not process long-unoccupied-period branches.
        - Does not parse .xlsm workbook input sheets.

    Raises:
        ValueError: If the contract is not ready for v0.96 binding.

    Examples:
        >>> c = build_monthly_solver_input_contract_from_example_v0_95()
        >>> len(monthly_contract_to_integrated_monthly_cases_v0_96(c))
        12

    Tests:
        Unit tests:
            - tests/test_monthly_preprocessor_orchestrator.py::test_contract_maps_to_twelve_integrated_cases
        Validation cases:
            - monthly_orchestrator_binding_v0_96

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the contract object.
    """
    validation = validate_monthly_contract_for_helper_binding_v0_96(contract)
    if not validation["numeric_execution_allowed"]:
        raise ValueError(str(validation["blocked_reason"]))
    cases: list[dict[str, Any]] = []
    for month_index in range(1, MONTH_COUNT + 1):
        cases.append(
            {
                "zone_id": contract.zone_id,
                "month_index": month_index,
                "control_parameters": {
                    "a_h_0": _month_value(contract.control.a_h_0, month_index, "a_h_0"),
                    "tau_h_0_h": _month_value(contract.control.tau_h_0_h, month_index, "tau_h_0_h"),
                    "a_c_0": _month_value(contract.control.a_c_0, month_index, "a_c_0"),
                    "tau_c_0_h": _month_value(contract.control.tau_c_0_h, month_index, "tau_c_0_h"),
                    "heating_ground_heat_transfer_adjusted_w_k": _month_value(contract.ground_boundary.heating_ground_heat_transfer_adjusted_w_k, month_index, "heating_ground_heat_transfer_adjusted_w_k"),
                    "cooling_ground_heat_transfer_adjusted_w_k": _month_value(contract.ground_boundary.cooling_ground_heat_transfer_adjusted_w_k, month_index, "cooling_ground_heat_transfer_adjusted_w_k"),
                    "intermittent_cooling_reduction_factor": _month_value(contract.control.intermittent_cooling_reduction_factor, month_index, "intermittent_cooling_reduction_factor"),
                    "operation_mode": contract.control.operation_mode_by_month[month_index - 1],
                    "has_long_unoccupied_period": bool(contract.control.has_long_unoccupied_period_by_month[month_index - 1]),
                },
                "monthly_transmission_heat_transfer": {
                    "zone_id": contract.zone_id,
                    "heating_transmission_heat_transfer_kwh": _month_value(contract.element_thermal_properties.transmission_heat_transfer_heating_kwh, month_index, "transmission_heat_transfer_heating_kwh"),
                    "cooling_transmission_heat_transfer_kwh": _month_value(contract.element_thermal_properties.transmission_heat_transfer_cooling_kwh, month_index, "transmission_heat_transfer_cooling_kwh"),
                    "heating_transmission_coefficient_excluding_ground_w_k": _month_value(contract.element_thermal_properties.transmission_coefficient_excluding_ground_heating_w_k, month_index, "transmission_coefficient_excluding_ground_heating_w_k"),
                    "cooling_transmission_coefficient_excluding_ground_w_k": _month_value(contract.element_thermal_properties.transmission_coefficient_excluding_ground_cooling_w_k, month_index, "transmission_coefficient_excluding_ground_cooling_w_k"),
                },
                "monthly_ventilation_heat_transfer": {
                    "zone_id": contract.zone_id,
                    "heating_ventilation_heat_transfer_kwh": _month_value(contract.use_profile.ventilation_heat_transfer_heating_kwh, month_index, "ventilation_heat_transfer_heating_kwh"),
                    "cooling_ventilation_heat_transfer_kwh": _month_value(contract.use_profile.ventilation_heat_transfer_cooling_kwh, month_index, "ventilation_heat_transfer_cooling_kwh"),
                    "heating_ventilation_heat_transfer_coefficient_w_k": _month_value(contract.use_profile.ventilation_heat_transfer_coefficient_heating_w_k, month_index, "ventilation_heat_transfer_coefficient_heating_w_k"),
                    "cooling_ventilation_heat_transfer_coefficient_w_k": _month_value(contract.use_profile.ventilation_heat_transfer_coefficient_cooling_w_k, month_index, "ventilation_heat_transfer_coefficient_cooling_w_k"),
                },
                "monthly_internal_heat_gains": {
                    "zone_id": contract.zone_id,
                    "overall_internal_heat_gains_heating_kwh": _month_value(contract.use_profile.internal_heat_gains_heating_kwh, month_index, "internal_heat_gains_heating_kwh"),
                    "overall_internal_heat_gains_cooling_kwh": _month_value(contract.use_profile.internal_heat_gains_cooling_kwh, month_index, "internal_heat_gains_cooling_kwh"),
                },
                "monthly_solar_heat_gains": {
                    "zone_id": contract.zone_id,
                    "overall_solar_heat_gains_heating_kwh": _month_value(contract.transparent_element_properties.solar_heat_gains_heating_kwh, month_index, "solar_heat_gains_heating_kwh"),
                    "overall_solar_heat_gains_cooling_kwh": _month_value(contract.transparent_element_properties.solar_heat_gains_cooling_kwh, month_index, "solar_heat_gains_cooling_kwh"),
                },
                "monthly_internal_effective_heat_capacity": {
                    "zone_id": contract.zone_id,
                    "internal_effective_heat_capacity_j_k": _month_value(contract.element_thermal_properties.internal_effective_heat_capacity_j_k, month_index, "internal_effective_heat_capacity_j_k"),
                },
                "contract_traceability": {
                    "climate_and_solar": contract.climate_and_solar.traceability.audit_reference,
                    "use_profile": contract.use_profile.traceability.audit_reference,
                    "element_thermal_properties": contract.element_thermal_properties.traceability.audit_reference,
                    "ground_boundary": contract.ground_boundary.traceability.audit_reference,
                    "transparent_element_properties": contract.transparent_element_properties.traceability.audit_reference,
                    "control": contract.control.traceability.audit_reference,
                },
            }
        )
    return cases


def execute_monthly_contract_to_helper_binding_v0_96(contract: MonthlySolverInputContract | None = None) -> dict[str, Any]:
    """
    Summary:
        Execute the v0.96 monthly contract-to-helper binding through the existing annual monthly helper loop.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.4 to 6.6.11 monthly method helper chain
        Annex: E-G where external product, shading, and dynamic transparent-element inputs feed monthly gain terms
        Equation/Table: Facade binding around implemented monthly helpers, not a new normative equation
        Audit ID: ISO52016_PROC_V096_MONTHLY_ORCHESTRATOR_EXECUTION
        Normative status: software orchestration wrapper

    Parameters:
        contract:
            Type: MonthlySolverInputContract | None
            Unit: mixed explicit contract units
            Meaning: Optional monthly solver input contract; when None, the package v0.95 example is used.
            Valid range: Twelve-month no-long-unoccupied-period contract or None.
            Source: external adapter or package example

    Returns:
        Type: dict[str, Any]
        Unit: mixed explicit units
        Meaning: Monthly annual-loop result, assembled MonthlySolverResultContract, and claim gates.

    Assumptions:
        - All preprocessor outputs are already calculated and traceable.
        - Existing monthly helper equations are the numerical execution path.

    Sign convention:
        - Contract energy terms are passed to the helper chain without sign inversion.
        - Heating and cooling result-contract values are positive monthly needs.

    Unit convention:
        - Energy fields are kWh, coefficients are W/K, and heat capacity is J/K.

    Applicability:
        - Applies to one-zone twelve-month monthly method contract bundles.

    Limitations:
        - This is a contract-to-helper execution route, not raw workbook extraction.
        - Long-unoccupied-period correction remains blocked in v0.96.
        - It is not Excel macro re-execution and not legal certification.

    Raises:
        ValueError: If the contract cannot be bound or executed by the current helper chain.

    Examples:
        >>> result = execute_monthly_contract_to_helper_binding_v0_96()
        >>> result['status']
        'monthly_contract_to_helper_binding_executed_no_raw_workbook_validation_claim'

    Tests:
        Unit tests:
            - tests/test_monthly_preprocessor_orchestrator.py::test_execute_binding_returns_result_contract
        Validation cases:
            - monthly_orchestrator_binding_v0_96

    Implementation notes:
        - This function is the first numerical monthly facade path from contracts, but it still uses preprocessed monthly terms and does not extract raw .xlsm input sheets.
    """
    solver_input = contract or build_monthly_solver_input_contract_from_example_v0_95()
    validation = validate_monthly_contract_for_helper_binding_v0_96(solver_input)
    if not validation["numeric_execution_allowed"]:
        raise ValueError(str(validation["blocked_reason"]))
    monthly_cases = monthly_contract_to_integrated_monthly_cases_v0_96(solver_input)
    annual_loop = run_monthly_annual_loop_6_6(monthly_cases)
    monthly_heating = tuple(float(v) for v in annual_loop["monthly_heating_needs_kwh"])
    monthly_cooling = tuple(float(v) for v in annual_loop["monthly_cooling_needs_kwh"])
    result_contract = MonthlySolverResultContract(
        contract_id=f"{solver_input.case_id}_monthly_result_v096",
        source_standard="ISO 52016-1 Clause 6.6 monthly helper chain",
        monthly_heating_need_kwh=monthly_heating,
        monthly_cooling_need_kwh=monthly_cooling,
        annual_summary=dict(annual_loop["annual_energy_needs"]),
        traceability=PreprocessorTraceabilityReference(
            source_package="standard_package_iso52016",
            source_standard="ISO 52016-1",
            source_version="v0.96_monthly_preprocessor_orchestrator_and_contract_to_helper_binding",
            validation_status="software_orchestrator_execution_not_raw_workbook_validation",
            audit_reference="ISO52016_PROC_V096_MONTHLY_ORCHESTRATOR_EXECUTION",
            notes="Monthly contract-to-helper execution uses preprocessed monthly contract values and existing Clause 6.6 helper chain.",
        ),
    )
    return {
        "status": "monthly_contract_to_helper_binding_executed_no_raw_workbook_validation_claim",
        "case_id": solver_input.case_id,
        "zone_id": solver_input.zone_id,
        "validation_status": validation,
        "months_checked": annual_loop["months_checked"],
        "monthly_cases_built": len(monthly_cases),
        "annual_loop_result": annual_loop,
        "result_contract": {
            "contract_id": result_contract.contract_id,
            "source_standard": result_contract.source_standard,
            "monthly_heating_need_kwh": list(result_contract.monthly_heating_need_kwh),
            "monthly_cooling_need_kwh": list(result_contract.monthly_cooling_need_kwh),
            "annual_summary": result_contract.annual_summary,
            "traceability": result_contract.traceability.__dict__,
        },
        "claim_gates": {
            "monthly_contract_to_helper_binding_available": True,
            "monthly_numeric_execution_from_contracts_claim_allowed": True,
            "raw_workbook_monthly_input_validation_claim_allowed": False,
            "long_unoccupied_period_branch_claim_allowed": False,
            "legal_certification_claim_allowed": False,
        },
        "limitations": [
            "Uses preprocessed monthly contract values rather than raw workbook sheets.",
            "Long-unoccupied-period branch selection is explicitly blocked in v0.96.",
            "Does not compare package results to BEST600/BEST940 raw monthly .xlsm input extraction.",
        ],
    }


def summarize_monthly_preprocessor_orchestrator_binding_v0_96() -> dict[str, Any]:
    """
    Summary:
        Summarize the v0.96 monthly preprocessor orchestrator and contract-to-helper binding state.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6 monthly method and 7.1 reporting
        Annex: E-G where monthly product-property and shading terms are external preprocessor outputs
        Equation/Table: Summary report, not a normative equation
        Audit ID: ISO52016_PROC_V096_MONTHLY_ORCHESTRATOR_SUMMARY
        Normative status: software audit/reporting support

    Parameters:
        None:
            Type: None
            Unit: not applicable
            Meaning: Function assembles package metadata and executes the package example contract.
            Valid range: Not applicable.
            Source: package data and examples

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless summary with nested kWh result data
        Meaning: Binding status, execution smoke result, claim gates, and remaining blockers.

    Assumptions:
        - The bundled example is structurally valid and contains no long-unoccupied-period months.
        - The summary remains conservative about validation claims.

    Sign convention:
        - Result contract uses positive heating and cooling needs.

    Unit convention:
        - Summary units are explicit in field names.

    Applicability:
        - Use in main.py, final audit integration, and handoff reports.

    Limitations:
        - Does not validate against cached Excel monthly sheets.
        - Does not perform raw xlsm monthly input extraction.

    Raises:
        FileNotFoundError: If v0.96 metadata or v0.95 example files are missing.
        ValueError: If the example cannot be bound to the monthly helper chain.

    Examples:
        >>> summary = summarize_monthly_preprocessor_orchestrator_binding_v0_96()
        >>> summary['claim_gates']['monthly_contract_to_helper_binding_available']
        True

    Tests:
        Unit tests:
            - tests/test_monthly_preprocessor_orchestrator.py::test_summary_reports_execution_and_claim_gates
        Validation cases:
            - monthly_orchestrator_binding_v0_96

    Implementation notes:
        - This summary must not be used as raw workbook validation evidence.
    """
    data = load_monthly_preprocessor_orchestrator_binding_v0_96()
    execution = execute_monthly_contract_to_helper_binding_v0_96()
    return {
        "audit_id": data["audit_id"],
        "package_version": data["package_version"],
        "status": data["status"],
        "binding_sequence": data["binding_sequence"],
        "execution_smoke_result": {
            "status": execution["status"],
            "case_id": execution["case_id"],
            "zone_id": execution["zone_id"],
            "months_checked": execution["months_checked"],
            "annual_summary": execution["result_contract"]["annual_summary"],
        },
        "claim_gates": data["claim_gates"],
        "remaining_blockers": data["remaining_blockers"],
        "next_steps": data["next_steps"],
    }


def write_monthly_preprocessor_orchestrator_binding_report_files(reports_dir: str | Path | None = None) -> dict[str, Any]:
    """
    Summary:
        Write v0.96 monthly preprocessor-orchestrator binding reports.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6 monthly method and 7.1 reporting
        Annex: E-G where monthly solar and product-property inputs are external preprocessor outputs
        Equation/Table: Report writer, not a normative equation
        Audit ID: ISO52016_PROC_V096_MONTHLY_ORCHESTRATOR_REPORT_WRITER
        Normative status: software audit/reporting support

    Parameters:
        reports_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional output directory for v0.96 report files.
            Valid range: Existing or creatable directory or None.
            Source: caller

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless summary
        Meaning: Summary dictionary written to JSON and Markdown reports.

    Assumptions:
        - The caller has permission to write to the selected reports directory.

    Sign convention:
        - Not applicable to report writing.

    Unit convention:
        - Units remain explicit in stored field names.

    Applicability:
        - Use for package generation and audit handoff.

    Limitations:
        - Report generation does not add validation evidence beyond the v0.96 smoke execution.

    Raises:
        OSError: If report files cannot be written.
        FileNotFoundError: If package metadata is missing.

    Examples:
        >>> summary = write_monthly_preprocessor_orchestrator_binding_report_files()
        >>> summary['package_version'].startswith('v0.96')
        True

    Tests:
        Unit tests:
            - tests/test_monthly_preprocessor_orchestrator.py::test_report_writer_creates_v096_files
        Validation cases:
            - monthly_orchestrator_binding_v0_96

    Implementation notes:
        - This function must not silently apply national choices.
    """
    summary = summarize_monthly_preprocessor_orchestrator_binding_v0_96()
    out_dir = Path(reports_dir) if reports_dir is not None else _package_root() / "reports"
    out_dir.mkdir(parents=True, exist_ok=True)
    json_path = out_dir / "monthly_preprocessor_orchestrator_binding_v0_96.json"
    md_path = out_dir / "monthly_preprocessor_orchestrator_binding_v0_96.md"
    json_path.write_text(json.dumps(summary, indent=2, ensure_ascii=False), encoding="utf-8")
    lines = [
        "# v0.96 monthly preprocessor orchestrator and contract-to-helper binding",
        "",
        f"Status: `{summary['status']}`",
        "",
        "## Execution smoke result",
        "",
        f"- Case: `{summary['execution_smoke_result']['case_id']}`",
        f"- Zone: `{summary['execution_smoke_result']['zone_id']}`",
        f"- Months checked: `{summary['execution_smoke_result']['months_checked']}`",
        f"- Annual heating need: `{summary['execution_smoke_result']['annual_summary']['annual_heating_need_kwh']}` kWh",
        f"- Annual cooling need: `{summary['execution_smoke_result']['annual_summary']['annual_cooling_need_kwh']}` kWh",
        "",
        "## Binding sequence",
        "",
    ]
    lines.extend(f"- `{item}`" for item in summary["binding_sequence"])
    lines.extend(["", "## Claim gates", ""])
    lines.extend(f"- `{key}` = `{value}`" for key, value in summary["claim_gates"].items())
    lines.extend(["", "## Remaining blockers", ""])
    lines.extend(f"- {item}" for item in summary["remaining_blockers"])
    md_path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    return summary
