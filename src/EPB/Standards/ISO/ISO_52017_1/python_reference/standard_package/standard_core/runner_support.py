"""Runner support for ISO 52017-1 final-audit examples."""

from __future__ import annotations

import json
from dataclasses import asdict, dataclass
from pathlib import Path
from typing import Any

from .calculation_procedure import (
    ProcedureScaffoldConfig,
    ProcedureTimeStepInput,
    run_calculation_procedure_scaffold,
)
from .coefficient_builder import (
    AirBalanceInput,
    InternalSurfaceBalanceInput,
    build_and_optionally_solve_surface_air_global_balance_c,
    surface_air_build_result_to_dict,
)
from .transient_conduction import (
    ConstructionLayer1D,
    TransientConductionOperatorInput,
    build_surface_air_system_with_transient_conduction_c,
    surface_transient_conduction_build_result_to_dict,
)
from .final_audit import package_root, run_final_audit, write_final_audit_reports, write_validation_placeholder_report
from .external_surface_boundary import (
    ExternalSurfaceBoundaryInput,
    TransientConductionWithExternalBoundaryInput,
    build_surface_air_system_with_external_surface_boundaries_c,
    surface_air_external_boundary_build_result_to_dict,
)
from .global_balance import (
    assemble_global_thermal_balance_system,
    global_balance_system_to_dict,
    node_equations_from_dense_matrix_c,
    solve_assembled_global_thermal_balance_c,
)
from .schema_validation import load_json_file, validate_json_file_against_schema
from .internal_longwave import (
    InternalLongwaveRadiosityInput,
    build_surface_air_system_with_internal_longwave_radiosity_c,
    surface_air_internal_longwave_build_result_to_dict,
)

from .internal_shortwave import (
    InternalShortwaveDistributionInput,
    SurfaceShortwaveDistributionInput,
    build_surface_air_system_with_internal_shortwave_distribution_c,
    surface_air_internal_shortwave_build_result_to_dict,
)
from .air_balance_terms import (
    DerivedAirBalanceTermsInput,
    PrescribedSensibleLoadInput,
    ThermalBridgeAirTermInput,
    VentilationAirTermInput,
    build_surface_air_system_with_derived_air_balance_terms_c,
    surface_air_derived_air_terms_build_result_to_dict,
)
from .load_control import (
    SensibleLoadControlInput,
    build_surface_air_system_with_load_control_c,
    surface_air_load_control_build_result_to_dict,
)
from .hourly_driver import (
    AirNodeCapacityInput,
    HourlyLoadControlTimeSeriesInput,
    HourlyLoadControlTimeStepInput,
    hourly_time_series_result_to_dict,
    run_hourly_load_control_time_series_c,
)
from .time_series_aggregation import (
    aggregate_hourly_load_control_time_series_c,
    hourly_load_control_aggregation_result_to_dict,
    time_series_aggregation_report_markdown_c,
)
from .latent_moisture_driver import (
    LatentMoistureTimeSeriesInput,
    LatentMoistureTimeStepInput,
    MoistureAirStorageInput,
    aggregate_latent_moisture_time_series_c,
    latent_moisture_aggregation_result_to_dict,
    latent_moisture_report_markdown_c,
    latent_moisture_time_series_result_to_dict,
    run_latent_moisture_time_series_c,
)
from .bestest_validation_interface import (
    bestest_validation_case_from_dict_c,
    bestest_validation_case_result_to_dict,
    bestest_validation_report_markdown_c,
    evaluate_bestest_validation_case_c,
)
from .bestest_data_adapter import (
    bestest_case_template_from_dict_c,
    bestest_external_data_adapter_report_markdown_c,
    bestest_external_data_adapter_result_to_dict,
    evaluate_bestest_template_with_external_data_c,
)
from .external_model_output_adapter import (
    bestest_external_model_output_case_from_dict_c,
    evaluate_bestest_template_with_external_model_outputs_c,
    external_model_output_adapter_report_markdown_c,
    external_model_output_adapter_result_to_dict,
)


@dataclass
class CaseRunResult:
    """
    Summary:
        Output structure for one run_case.py execution.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Table/Equation: Calculation report requirement
        Audit ID: CL-52017-026

    Fields:
        case_id:
            Type: str
            Unit: dimensionless
            Meaning: User-facing case identifier.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        model:
            Type: str
            Unit: dimensionless
            Meaning: Requested model identifier.
            Required: yes
            Default: none
            Valid range: calculation_procedure_scaffold, global_balance_assembly_demo, surface_air_coefficient_builder_demo, surface_air_transient_conduction_builder_demo or surface_air_external_boundary_builder_demo or surface_air_internal_longwave_radiosity_builder_demo or surface_air_internal_shortwave_distribution_builder_demo or surface_air_derived_air_balance_terms_builder_demo or surface_air_load_control_setpoint_solver_demo or hourly_load_control_time_series_driver_demo or hourly_load_control_aggregation_report_demo or hourly_load_control_aggregation_report_demo.
        status:
            Type: str
            Unit: dimensionless
            Meaning: Execution status.
            Required: yes
            Default: none
            Valid range: completed_calculation_procedure_scaffold or completed_global_balance_assembly_demo.
        outputs:
            Type: dict[str, Any]
            Unit: dimensionless
            Meaning: Machine-readable output values or audit references.
            Required: yes
            Default: none
            Valid range: JSON-serializable dictionary.
        report_files:
            Type: dict[str, str]
            Unit: dimensionless
            Meaning: Written report files.
            Required: yes
            Default: none
            Valid range: Dictionary of file paths.

    Validation:
        - model shall be one of the package-supported final runner models.
        - status shall describe a completed runner execution.

    Used by:
        - standard_core.runner_support.run_case_file
        - run_case.py
    """

    case_id: str
    model: str
    status: str
    outputs: dict[str, Any]
    report_files: dict[str, str]


def run_case_file(case_file_path: str | Path, root_path: str | Path | None = None) -> CaseRunResult:
    """
    Summary:
        Validate and run an ISO 52017-1 v1.0 package example case.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.3, 6.4.7, 6.4.8 and 7.1
        Annex: None
        Equation/Table: Table 3 input interface, calculation steps, boundary conditions and report requirement
        Audit ID: TB-52017-005; CL-52017-022; CL-52017-023; CL-52017-026
        Normative status: normative

    Mathematical form:
        validate input JSON -> dispatch selected audited model -> run final audit -> write output and reports

    Parameters:
        case_file_path:
            Type: str | pathlib.Path
            Unit: dimensionless
            Meaning: Path to a case JSON file.
            Valid range: Existing JSON file matching schemas/minimal_case.schema.json.
            Source: user input
        root_path:
            Type: str | pathlib.Path | None
            Unit: dimensionless
            Meaning: Optional package root path; if None, resolve from package location.
            Valid range: Existing package root path.
            Source: package runtime or test fixture

    Returns:
        Type: CaseRunResult
        Unit: dimensionless
        Meaning: Case execution summary and report paths.

    Assumptions:
        - v1.0 supports the previous runners plus a BESTEST / ANSI ASHRAE 140 external model-output adapter demo.
        - The scaffold, global-balance demo, coefficient-builder demo, transient-conduction demo, external-boundary demo and internal-longwave demo wire audited kernels and explicit terms; they are not full ISO 52016-1 application solvers.

    Sign convention:
        - The runner preserves the sign conventions of the called equation kernels.

    Unit convention:
        - No unit conversion is performed by the runner.

    Applicability:
        - Use to verify package plumbing, schema validation, reporting and procedure-level scaffold execution.

    Limitations:
        - Does not calculate a complete transient zone trajectory or run BESTEST validation.

    Raises:
        ValueError: If schema validation fails or the requested model is unsupported.
        OSError: If output or report files cannot be written.

    Examples:
        >>> result = run_case_file('examples/minimal_case_example.json')
        >>> result.status in {'completed_global_balance_assembly_demo', 'completed_calculation_procedure_scaffold', 'completed_surface_air_coefficient_builder_demo', 'completed_surface_air_internal_longwave_radiosity_builder_demo'}
        True

    Tests:
        Unit tests:
            - tests/test_runner.py::test_run_case_file_writes_outputs
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    root = Path(root_path) if root_path is not None else package_root()
    schema_path = root / "schemas" / "minimal_case.schema.json"
    errors = validate_json_file_against_schema(case_file_path, schema_path)
    if errors:
        raise ValueError("Input schema validation failed: " + "; ".join(errors))
    data = load_json_file(case_file_path)

    if data.get("model") == "calculation_procedure_scaffold":
        status, outputs, run_report_body = _run_calculation_procedure_scaffold_case(data)
    elif data.get("model") == "global_balance_assembly_demo":
        status, outputs, run_report_body = _run_global_balance_assembly_demo_case(data)
    elif data.get("model") == "surface_air_coefficient_builder_demo":
        status, outputs, run_report_body = _run_surface_air_coefficient_builder_demo_case(data)
    elif data.get("model") == "surface_air_transient_conduction_builder_demo":
        status, outputs, run_report_body = _run_surface_air_transient_conduction_builder_demo_case(data)
    elif data.get("model") == "surface_air_external_boundary_builder_demo":
        status, outputs, run_report_body = _run_surface_air_external_boundary_builder_demo_case(data)
    elif data.get("model") == "surface_air_internal_longwave_radiosity_builder_demo":
        status, outputs, run_report_body = _run_surface_air_internal_longwave_radiosity_builder_demo_case(data)
    elif data.get("model") == "surface_air_internal_shortwave_distribution_builder_demo":
        status, outputs, run_report_body = _run_surface_air_internal_shortwave_distribution_builder_demo_case(data)
    elif data.get("model") == "surface_air_derived_air_balance_terms_builder_demo":
        status, outputs, run_report_body = _run_surface_air_derived_air_balance_terms_builder_demo_case(data)
    elif data.get("model") == "surface_air_load_control_setpoint_solver_demo":
        status, outputs, run_report_body = _run_surface_air_load_control_setpoint_solver_demo_case(data)
    elif data.get("model") == "hourly_load_control_time_series_driver_demo":
        status, outputs, run_report_body = _run_hourly_load_control_time_series_driver_demo_case(data)
    elif data.get("model") == "hourly_load_control_aggregation_report_demo":
        status, outputs, run_report_body = _run_hourly_load_control_aggregation_report_demo_case(data)
    elif data.get("model") == "latent_moisture_time_series_driver_demo":
        status, outputs, run_report_body = _run_latent_moisture_time_series_driver_demo_case(data)
    elif data.get("model") == "bestest_validation_interface_demo":
        status, outputs, run_report_body = _run_bestest_validation_interface_demo_case(data)
    elif data.get("model") == "bestest_case_template_external_data_adapter_demo":
        status, outputs, run_report_body = _run_bestest_case_template_external_data_adapter_demo_case(data, root)
    elif data.get("model") == "bestest_external_model_output_adapter_demo":
        status, outputs, run_report_body = _run_bestest_external_model_output_adapter_demo_case(data, root)
    else:
        raise ValueError("v1.0 supports model='calculation_procedure_scaffold', model='global_balance_assembly_demo', model='surface_air_coefficient_builder_demo', model='surface_air_transient_conduction_builder_demo', model='surface_air_external_boundary_builder_demo', model='surface_air_internal_longwave_radiosity_builder_demo', model='surface_air_internal_shortwave_distribution_builder_demo', model='surface_air_derived_air_balance_terms_builder_demo', model='surface_air_load_control_setpoint_solver_demo', model='hourly_load_control_time_series_driver_demo', model='hourly_load_control_aggregation_report_demo', model='latent_moisture_time_series_driver_demo', model='bestest_validation_interface_demo', model='bestest_case_template_external_data_adapter_demo' or model='bestest_external_model_output_adapter_demo'.")

    summary = run_final_audit(root)
    final_paths = write_final_audit_reports(summary, root)
    validation_paths = write_validation_placeholder_report(root)
    outputs.update(
        {
            "total_equations": summary.total_equations,
            "implemented_equations": summary.implemented_equations,
            "unresolved_equations": summary.unresolved_equations,
            "total_tables": summary.total_tables,
            "unresolved_tables": summary.unresolved_tables,
        }
    )

    outputs_dir = root / "outputs"
    outputs_dir.mkdir(exist_ok=True)
    result = CaseRunResult(
        case_id=data["case_id"],
        model=data["model"],
        status=status,
        outputs=outputs,
        report_files={"final_audit_md": final_paths["markdown"], "validation_md": validation_paths["markdown"]},
    )
    output_path = outputs_dir / f"{data['case_id']}_outputs.json"
    output_path.write_text(json.dumps(asdict(result), indent=2, ensure_ascii=False), encoding="utf-8")

    human_report = root / "reports" / f"{data['case_id']}_run_report.md"
    human_report.write_text(run_report_body, encoding="utf-8")
    result.report_files["case_report_md"] = str(human_report)
    result.report_files["case_outputs_json"] = str(output_path)
    output_path.write_text(json.dumps(asdict(result), indent=2, ensure_ascii=False), encoding="utf-8")
    return result


def _run_core_equations_demo(data: dict[str, Any]) -> tuple[str, dict[str, Any], str]:
    from .temperatures import mean_radiant_temperature_c, operative_temperature_c
    from .convection import surface_convective_flux_w_m2
    from .ventilation import latent_ventilation_heat_flow_w, sensible_ventilation_heat_flow_w

    inputs = data["inputs"]
    ventilation = inputs["ventilation"]
    mean_radiant_c = mean_radiant_temperature_c(inputs["surface_temperatures_c"], inputs["surface_areas_m2"])
    operative_c = operative_temperature_c(inputs["air_fraction"], inputs["internal_air_temperature_c"], mean_radiant_c)
    convective_flux_w_m2 = surface_convective_flux_w_m2(
        inputs["convective_coefficient_w_m2k"],
        inputs["surface_temperature_c"],
        inputs["adjacent_air_temperature_c"],
    )
    sensible_ventilation_w = sensible_ventilation_heat_flow_w(
        ventilation["specific_heat_capacity_air_j_kgk"],
        ventilation["dry_air_density_kg_m3"],
        ventilation["volume_air_flow_rate_m3_s"],
        ventilation["supply_air_temperature_c"],
        inputs["internal_air_temperature_c"],
    )
    latent_ventilation_w = latent_ventilation_heat_flow_w(
        ventilation["latent_heat_of_vaporization_j_kg"],
        ventilation["dry_air_density_kg_m3"],
        ventilation["volume_air_flow_rate_m3_s"],
        ventilation["supply_moisture_content_kg_kg"],
        ventilation["internal_moisture_content_kg_kg"],
    )
    outputs = {
        "mean_radiant_temperature_c": mean_radiant_c,
        "operative_temperature_c": operative_c,
        "surface_convective_flux_w_m2": convective_flux_w_m2,
        "sensible_ventilation_heat_flow_w": sensible_ventilation_w,
        "latent_ventilation_heat_flow_w": latent_ventilation_w,
    }
    report = (
        f"# Case run report - {data['case_id']}\n\n"
        f"Model: `{data['model']}`\n\n"
        "Status: `completed_core_equations_demo`\n\n"
        "Selected ISO 52017-1 v0.8 equation kernels were executed. This run is not a full hourly/subhourly zone simulation.\n"
    )
    return "completed_core_equations_demo", outputs, report


def _run_calculation_procedure_scaffold_case(data: dict[str, Any]) -> tuple[str, dict[str, Any], str]:
    inputs = data["inputs"]
    config = ProcedureScaffoldConfig(
        time_interval_s=inputs["time_interval_s"],
        calculation_period_type=inputs["calculation_period_type"],
        initialization_cycle_repetitions=inputs["initialization_cycle_repetitions"],
        boundary_condition_type=inputs["boundary_condition_type"],
        load_solution_mode=inputs.get("load_solution_mode", "given_as_input"),
        moisture_solution_mode=inputs.get("moisture_solution_mode", "given_as_input"),
    )
    steps = []
    for index, step_data in enumerate(inputs["time_steps"]):
        ventilation = step_data["ventilation"]
        steps.append(
            ProcedureTimeStepInput(
                time_index=index,
                air_fraction=step_data["air_fraction"],
                internal_air_temperature_c=step_data["internal_air_temperature_c"],
                surface_temperatures_c=step_data["surface_temperatures_c"],
                surface_areas_m2=step_data["surface_areas_m2"],
                convective_coefficient_w_m2k=step_data["convective_coefficient_w_m2k"],
                surface_temperature_c=step_data["surface_temperature_c"],
                adjacent_air_temperature_c=step_data["adjacent_air_temperature_c"],
                specific_heat_capacity_air_j_kgk=ventilation["specific_heat_capacity_air_j_kgk"],
                dry_air_density_kg_m3=ventilation["dry_air_density_kg_m3"],
                volume_air_flow_rate_m3_s=ventilation["volume_air_flow_rate_m3_s"],
                supply_air_temperature_c=ventilation["supply_air_temperature_c"],
                latent_heat_of_vaporization_j_kg=ventilation["latent_heat_of_vaporization_j_kg"],
                supply_moisture_content_kg_kg=ventilation["supply_moisture_content_kg_kg"],
                internal_moisture_content_kg_kg=ventilation["internal_moisture_content_kg_kg"],
            )
        )
    scaffold_result = run_calculation_procedure_scaffold(config, steps)
    outputs = asdict(scaffold_result)
    report = (
        f"# Case run report - {data['case_id']}\n\n"
        f"Model: `{data['model']}`\n\n"
        "Status: `completed_calculation_procedure_scaffold`\n\n"
        f"Initialization strategy: `{scaffold_result.initialization_strategy}`\n\n"
        f"Boundary-condition status: `{scaffold_result.boundary_condition_status}`\n\n"
        f"Actual time steps: `{len(scaffold_result.actual_time_step_results)}`\n\n"
        f"Initialization time steps: `{len(scaffold_result.initialization_time_step_results)}`\n\n"
        "This is a transparent generic procedure scaffold. It does not perform complete transient conduction, ground-coupled, multi-zone or BESTEST validation calculations.\n"
    )
    return scaffold_result.status, outputs, report


def _run_global_balance_assembly_demo_case(data: dict[str, Any]) -> tuple[str, dict[str, Any], str]:
    inputs = data["inputs"]
    rows = node_equations_from_dense_matrix_c(
        inputs["coefficient_matrix"],
        inputs["known_terms"],
        inputs.get("row_source_formulas"),
        inputs.get("row_notes"),
    )
    system = assemble_global_thermal_balance_system(inputs["number_of_internal_surfaces"], rows)
    solution = solve_assembled_global_thermal_balance_c(system)
    outputs = {
        "system": global_balance_system_to_dict(system),
        "unknown_labels": solution.unknown_labels,
        "temperatures_c": solution.temperatures_c,
        "temperature_by_label": solution.temperature_by_label,
        "residuals": solution.residuals,
        "max_abs_residual": max(abs(value) for value in solution.residuals) if solution.residuals else 0.0,
    }
    report = (
        f"# Case run report - {data['case_id']}\n\n"
        f"Model: `{data['model']}`\n\n"
        "Status: `completed_global_balance_assembly_demo`\n\n"
        f"Unknown labels: `{', '.join(solution.unknown_labels)}`\n\n"
        f"Solved temperatures [degC]: `{solution.temperatures_c}`\n\n"
        f"Maximum absolute row residual: `{outputs['max_abs_residual']}`\n\n"
        "This run assembles and solves a transparent Formula (10) matrix supplied in the input file. "
        "It does not derive row coefficients from geometry, constructions, long-wave exchange, solar distribution, or HVAC controls.\n"
    )
    return "completed_global_balance_assembly_demo", outputs, report

def _run_surface_air_coefficient_builder_demo_case(data: dict[str, Any]) -> tuple[str, dict[str, Any], str]:
    inputs = data["inputs"]
    surfaces = [
        InternalSurfaceBalanceInput(
            surface_index=item["surface_index"],
            area_m2=item["area_m2"],
            convective_coefficient_w_m2k=item["convective_coefficient_w_m2k"],
            additional_surface_temperature_coefficient_w_m2k=item.get("additional_surface_temperature_coefficient_w_m2k", 0.0),
            known_heat_flux_to_surface_w_m2=item.get("known_heat_flux_to_surface_w_m2", 0.0),
            source_note=item.get("source_note", ""),
        )
        for item in inputs["surface_balance_terms"]
    ]
    air_terms = inputs.get("air_balance_terms", {})
    air_balance = AirBalanceInput(
        known_heat_flow_to_air_w=air_terms.get("known_heat_flow_to_air_w", 0.0),
        additional_air_temperature_coefficient_w_k=air_terms.get("additional_air_temperature_coefficient_w_k", 0.0),
        air_capacity_heat_flow_w=air_terms.get("air_capacity_heat_flow_w", 0.0),
        source_note=air_terms.get("source_note", ""),
    )
    build_result = build_and_optionally_solve_surface_air_global_balance_c(surfaces, air_balance, inputs.get("solve", True))
    build_payload = surface_air_build_result_to_dict(build_result)
    solution = build_payload.get("solution") or {}
    outputs = {
        "system": build_payload["system"],
        "assembly_notes": build_payload["assembly_notes"],
        "unknown_labels": (solution.get("unknown_labels") or build_payload["system"]["unknown_labels"]),
        "temperatures_c": solution.get("temperatures_c"),
        "temperature_by_label": solution.get("temperature_by_label"),
        "residuals": solution.get("residuals"),
        "max_abs_residual": solution.get("max_abs_residual"),
    }
    report = (
        f"# Case run report - {data['case_id']}\n\n"
        f"Model: `{data['model']}`\n\n"
        "Status: `completed_surface_air_coefficient_builder_demo`\n\n"
        f"Unknown labels: `{', '.join(outputs['unknown_labels'])}`\n\n"
        f"Solved temperatures [degC]: `{outputs['temperatures_c']}`\n\n"
        f"Maximum absolute row residual: `{outputs['max_abs_residual']}`\n\n"
        "This run builds Formula (10) coefficients from explicit internal-surface and internal-air terms. "
        "It does not derive full physical coefficients from construction layers, radiosity, solar geometry, controls, ground coupling or multi-zone coupling.\n"
    )
    return "completed_surface_air_coefficient_builder_demo", outputs, report

def _run_surface_air_transient_conduction_builder_demo_case(data: dict[str, Any]) -> tuple[str, dict[str, Any], str]:
    inputs = data["inputs"]
    surfaces = [
        InternalSurfaceBalanceInput(
            surface_index=item["surface_index"],
            area_m2=item["area_m2"],
            convective_coefficient_w_m2k=item["convective_coefficient_w_m2k"],
            additional_surface_temperature_coefficient_w_m2k=item.get("additional_surface_temperature_coefficient_w_m2k", 0.0),
            known_heat_flux_to_surface_w_m2=item.get("known_heat_flux_to_surface_w_m2", 0.0),
            source_note=item.get("source_note", ""),
        )
        for item in inputs["surface_balance_terms"]
    ]
    conduction_inputs: dict[int, TransientConductionOperatorInput] = {}
    for item in inputs.get("transient_conduction_operators", []):
        layers = [
            ConstructionLayer1D(
                thickness_m=layer["thickness_m"],
                thermal_conductivity_w_mk=layer["thermal_conductivity_w_mk"],
                density_kg_m3=layer["density_kg_m3"],
                specific_heat_capacity_j_kgk=layer["specific_heat_capacity_j_kgk"],
                node_count=layer.get("node_count", 1),
                source_term_w_m3=layer.get("source_term_w_m3", 0.0),
            )
            for layer in item["layers"]
        ]
        conduction_inputs[item["surface_index"]] = TransientConductionOperatorInput(
            layers=layers,
            time_interval_s=item["time_interval_s"],
            previous_node_temperatures_c=item["previous_node_temperatures_c"],
            outer_boundary_temperature_c=item["outer_boundary_temperature_c"],
            source_note=item.get("source_note", ""),
        )
    air_terms = inputs.get("air_balance_terms", {})
    air_balance = AirBalanceInput(
        known_heat_flow_to_air_w=air_terms.get("known_heat_flow_to_air_w", 0.0),
        additional_air_temperature_coefficient_w_k=air_terms.get("additional_air_temperature_coefficient_w_k", 0.0),
        air_capacity_heat_flow_w=air_terms.get("air_capacity_heat_flow_w", 0.0),
        source_note=air_terms.get("source_note", ""),
    )
    result = build_surface_air_system_with_transient_conduction_c(
        surfaces,
        conduction_inputs,
        air_balance,
        inputs.get("solve", True),
    )
    payload = surface_transient_conduction_build_result_to_dict(result)
    surface_air_payload = payload["surface_air_result"]
    solution = surface_air_payload.get("solution") or {}
    outputs = {
        "conduction_operators": payload["conduction_operators"],
        "modified_surface_inputs": payload["modified_surface_inputs"],
        "system": surface_air_payload["system"],
        "assembly_notes": surface_air_payload["assembly_notes"],
        "transient_conduction_notes": payload["notes"],
        "unknown_labels": (solution.get("unknown_labels") or surface_air_payload["system"]["unknown_labels"]),
        "temperatures_c": solution.get("temperatures_c"),
        "temperature_by_label": solution.get("temperature_by_label"),
        "residuals": solution.get("residuals"),
        "max_abs_residual": solution.get("max_abs_residual"),
    }
    operator_count = len(outputs["conduction_operators"])
    report = (
        f"# Case run report - {data['case_id']}\n\n"
        f"Model: `{data['model']}`\n\n"
        "Status: `completed_surface_air_transient_conduction_builder_demo`\n\n"
        f"Transient conduction operators built: `{operator_count}`\n\n"
        f"Unknown labels: `{', '.join(outputs['unknown_labels'])}`\n\n"
        f"Solved temperatures [degC]: `{outputs['temperatures_c']}`\n\n"
        f"Maximum absolute row residual: `{outputs['max_abs_residual']}`\n\n"
        "This run derives Formula (4) conduction terms from one-dimensional backward-Euler operators based on Formulae (11)-(12), "
        "then inserts those terms into the existing Formula (10) surface-air builder. It still does not derive radiosity, solar geometry, controls, "
        "external surface physics, ISO 13370 ground coupling or multi-zone coupling.\n"
    )
    return "completed_surface_air_transient_conduction_builder_demo", outputs, report



def _run_surface_air_external_boundary_builder_demo_case(data: dict[str, Any]) -> tuple[str, dict[str, Any], str]:
    inputs = data["inputs"]
    surfaces = [
        InternalSurfaceBalanceInput(
            surface_index=item["surface_index"],
            area_m2=item["area_m2"],
            convective_coefficient_w_m2k=item["convective_coefficient_w_m2k"],
            additional_surface_temperature_coefficient_w_m2k=item.get("additional_surface_temperature_coefficient_w_m2k", 0.0),
            known_heat_flux_to_surface_w_m2=item.get("known_heat_flux_to_surface_w_m2", 0.0),
            source_note=item.get("source_note", ""),
        )
        for item in inputs["surface_balance_terms"]
    ]
    external_operator_inputs: dict[int, TransientConductionWithExternalBoundaryInput] = {}
    for item in inputs.get("external_boundary_conduction_operators", []):
        layers = [
            ConstructionLayer1D(
                thickness_m=layer["thickness_m"],
                thermal_conductivity_w_mk=layer["thermal_conductivity_w_mk"],
                density_kg_m3=layer["density_kg_m3"],
                specific_heat_capacity_j_kgk=layer["specific_heat_capacity_j_kgk"],
                node_count=layer.get("node_count", 1),
                source_term_w_m3=layer.get("source_term_w_m3", 0.0),
            )
            for layer in item["layers"]
        ]
        boundary = item["external_boundary"]
        external_boundary = ExternalSurfaceBoundaryInput(
            external_convective_coefficient_w_m2k=boundary["external_convective_coefficient_w_m2k"],
            external_air_temperature_c=boundary["external_air_temperature_c"],
            solar_absorptance=boundary["solar_absorptance"],
            sunlit_factor=boundary["sunlit_factor"],
            direct_irradiance_w_m2=boundary["direct_irradiance_w_m2"],
            diffuse_irradiance_w_m2=boundary["diffuse_irradiance_w_m2"],
            surface_emissivity=boundary["surface_emissivity"],
            longwave_reference_external_air_temperature_k=boundary["longwave_reference_external_air_temperature_k"],
            longwave_reference_external_surface_temperature_k=boundary["longwave_reference_external_surface_temperature_k"],
            sky_view_factor=boundary["sky_view_factor"],
            sky_temperature_k=boundary["sky_temperature_k"],
            source_note=boundary.get("source_note", ""),
        )
        external_operator_inputs[item["surface_index"]] = TransientConductionWithExternalBoundaryInput(
            layers=layers,
            time_interval_s=item["time_interval_s"],
            previous_node_temperatures_c=item["previous_node_temperatures_c"],
            external_boundary=external_boundary,
            source_note=item.get("source_note", ""),
        )
    air_terms = inputs.get("air_balance_terms", {})
    air_balance = AirBalanceInput(
        known_heat_flow_to_air_w=air_terms.get("known_heat_flow_to_air_w", 0.0),
        additional_air_temperature_coefficient_w_k=air_terms.get("additional_air_temperature_coefficient_w_k", 0.0),
        air_capacity_heat_flow_w=air_terms.get("air_capacity_heat_flow_w", 0.0),
        source_note=air_terms.get("source_note", ""),
    )
    result = build_surface_air_system_with_external_surface_boundaries_c(
        surfaces,
        external_operator_inputs,
        air_balance,
        inputs.get("solve", True),
    )
    payload = surface_air_external_boundary_build_result_to_dict(result)
    surface_air_payload = payload["surface_air_result"]
    solution = surface_air_payload.get("solution") or {}
    outputs = {
        "external_boundary_operators": payload["external_boundary_operators"],
        "modified_surface_inputs": payload["modified_surface_inputs"],
        "system": surface_air_payload["system"],
        "assembly_notes": surface_air_payload["assembly_notes"],
        "external_boundary_notes": payload["notes"],
        "unknown_labels": (solution.get("unknown_labels") or surface_air_payload["system"]["unknown_labels"]),
        "temperatures_c": solution.get("temperatures_c"),
        "temperature_by_label": solution.get("temperature_by_label"),
        "residuals": solution.get("residuals"),
        "max_abs_residual": solution.get("max_abs_residual"),
    }
    operator_count = len(outputs["external_boundary_operators"])
    report = (
        f"# Case run report - {data['case_id']}\n\n"
        f"Model: `{data['model']}`\n\n"
        "Status: `completed_surface_air_external_boundary_builder_demo`\n\n"
        f"External-surface boundary operators built: `{operator_count}`\n\n"
        f"Unknown labels: `{', '.join(outputs['unknown_labels'])}`\n\n"
        f"Solved temperatures [degC]: `{outputs['temperatures_c']}`\n\n"
        f"Maximum absolute row residual: `{outputs['max_abs_residual']}`\n\n"
        "This run derives Formula (9) external-surface terms from external convection, short-wave absorption and long-wave sky exchange, "
        "then condenses them with one-dimensional backward-Euler conduction into Formula (4) and Formula (10) coefficients. "
        "It still does not derive solar projection, shading geometry, sky temperature, exterior h_c, radiosity, controls, ISO 13370 ground coupling or multi-zone coupling.\n"
    )
    return "completed_surface_air_external_boundary_builder_demo", outputs, report


def _run_surface_air_internal_longwave_radiosity_builder_demo_case(data: dict[str, Any]) -> tuple[str, dict[str, Any], str]:
    inputs = data["inputs"]
    surfaces = [
        InternalSurfaceBalanceInput(
            surface_index=item["surface_index"],
            area_m2=item["area_m2"],
            convective_coefficient_w_m2k=item["convective_coefficient_w_m2k"],
            additional_surface_temperature_coefficient_w_m2k=item.get("additional_surface_temperature_coefficient_w_m2k", 0.0),
            known_heat_flux_to_surface_w_m2=item.get("known_heat_flux_to_surface_w_m2", 0.0),
            source_note=item.get("source_note", ""),
        )
        for item in inputs["surface_balance_terms"]
    ]
    lw_data = inputs["internal_longwave_radiosity"]
    longwave_input = InternalLongwaveRadiosityInput(
        view_factor_matrix=lw_data["view_factor_matrix"],
        surface_reflectances=lw_data["surface_reflectances"],
        surface_emissivities=lw_data["surface_emissivities"],
        reference_surface_temperatures_c=lw_data["reference_surface_temperatures_c"],
        stefan_boltzmann_w_m2k4=lw_data.get("stefan_boltzmann_w_m2k4", 5.670e-8),
        source_note=lw_data.get("source_note", ""),
    )
    air_terms = inputs.get("air_balance_terms", {})
    air_balance = AirBalanceInput(
        known_heat_flow_to_air_w=air_terms.get("known_heat_flow_to_air_w", 0.0),
        additional_air_temperature_coefficient_w_k=air_terms.get("additional_air_temperature_coefficient_w_k", 0.0),
        air_capacity_heat_flow_w=air_terms.get("air_capacity_heat_flow_w", 0.0),
        source_note=air_terms.get("source_note", ""),
    )
    result = build_surface_air_system_with_internal_longwave_radiosity_c(
        surfaces,
        longwave_input,
        air_balance,
        inputs.get("solve", True),
    )
    payload = surface_air_internal_longwave_build_result_to_dict(result)
    surface_air_payload = payload["surface_air_result"]
    solution = surface_air_payload.get("solution") or {}
    outputs = {
        "longwave_linearization": payload["longwave_linearization"],
        "system": surface_air_payload["system"],
        "assembly_notes": surface_air_payload["assembly_notes"],
        "internal_longwave_notes": payload["notes"],
        "unknown_labels": (solution.get("unknown_labels") or surface_air_payload["system"]["unknown_labels"]),
        "temperatures_c": solution.get("temperatures_c"),
        "temperature_by_label": solution.get("temperature_by_label"),
        "residuals": solution.get("residuals"),
        "max_abs_residual": solution.get("max_abs_residual"),
    }
    surface_count = len(outputs["longwave_linearization"]["reference_surface_temperatures_c"])
    report = (
        f"# Case run report - {data['case_id']}\n\n"
        f"Model: `{data['model']}`\n\n"
        "Status: `completed_surface_air_internal_longwave_radiosity_builder_demo`\n\n"
        f"Internal long-wave surfaces linearized: `{surface_count}`\n\n"
        f"Unknown labels: `{', '.join(outputs['unknown_labels'])}`\n\n"
        f"Solved temperatures [degC]: `{outputs['temperatures_c']}`\n\n"
        f"Maximum absolute row residual: `{outputs['max_abs_residual']}`\n\n"
        "This run derives Formula (29)-(30) internal long-wave radiosity terms as a tangent-linear surface-to-surface operator, "
        "then inserts those terms into Formula (4) surface rows and the Formula (10) global balance. "
        "It still does not derive view factors from geometry, perform nonlinear radiosity iteration, derive solar projection/shading, controls, ISO 13370 ground coupling or multi-zone coupling.\n"
    )
    return "completed_surface_air_internal_longwave_radiosity_builder_demo", outputs, report


def _run_surface_air_internal_shortwave_distribution_builder_demo_case(data: dict[str, Any]) -> tuple[str, dict[str, Any], str]:
    inputs = data["inputs"]
    surfaces = [
        InternalSurfaceBalanceInput(
            surface_index=item["surface_index"],
            area_m2=item["area_m2"],
            convective_coefficient_w_m2k=item["convective_coefficient_w_m2k"],
            additional_surface_temperature_coefficient_w_m2k=item.get("additional_surface_temperature_coefficient_w_m2k", 0.0),
            known_heat_flux_to_surface_w_m2=item.get("known_heat_flux_to_surface_w_m2", 0.0),
            source_note=item.get("source_note", ""),
        )
        for item in inputs["surface_balance_terms"]
    ]
    sw_data = inputs["internal_shortwave_distribution"]
    shortwave_input = InternalShortwaveDistributionInput(
        direct_irradiance_w_m2=sw_data["direct_irradiance_w_m2"],
        direct_solar_transmittance=sw_data["direct_solar_transmittance"],
        sunlit_glazing_area_m2=sw_data["sunlit_glazing_area_m2"],
        diffuse_irradiance_w_m2=sw_data["diffuse_irradiance_w_m2"],
        diffuse_solar_transmittance=sw_data["diffuse_solar_transmittance"],
        glazing_area_m2=sw_data["glazing_area_m2"],
        solar_to_air_factor=sw_data["solar_to_air_factor"],
        solar_loss_factor=sw_data["solar_loss_factor"],
        surface_distributions=[
            SurfaceShortwaveDistributionInput(
                surface_index=item["surface_index"],
                distribution_factor=item["distribution_factor"],
                source_note=item.get("source_note", ""),
            )
            for item in sw_data["surface_distributions"]
        ],
        source_note=sw_data.get("source_note", ""),
    )
    air_terms = inputs.get("air_balance_terms", {})
    air_balance = AirBalanceInput(
        known_heat_flow_to_air_w=air_terms.get("known_heat_flow_to_air_w", 0.0),
        additional_air_temperature_coefficient_w_k=air_terms.get("additional_air_temperature_coefficient_w_k", 0.0),
        air_capacity_heat_flow_w=air_terms.get("air_capacity_heat_flow_w", 0.0),
        source_note=air_terms.get("source_note", ""),
    )
    result = build_surface_air_system_with_internal_shortwave_distribution_c(
        surfaces,
        air_balance,
        shortwave_input,
        inputs.get("solve", True),
    )
    payload = surface_air_internal_shortwave_build_result_to_dict(result)
    surface_air_payload = payload["surface_air_result"]
    solution = surface_air_payload.get("solution") or {}
    outputs = {
        "shortwave_distribution": payload["shortwave_distribution"],
        "augmented_surface_inputs": payload["augmented_surface_inputs"],
        "augmented_air_balance_input": payload["augmented_air_balance_input"],
        "system": surface_air_payload["system"],
        "assembly_notes": surface_air_payload["assembly_notes"],
        "internal_shortwave_notes": payload["notes"],
        "unknown_labels": (solution.get("unknown_labels") or surface_air_payload["system"]["unknown_labels"]),
        "temperatures_c": solution.get("temperatures_c"),
        "temperature_by_label": solution.get("temperature_by_label"),
        "residuals": solution.get("residuals"),
        "max_abs_residual": solution.get("max_abs_residual"),
    }
    report = (
        f"# Case run report - {data['case_id']}\n\n"
        f"Model: `{data['model']}`\n\n"
        "Status: `completed_surface_air_internal_shortwave_distribution_builder_demo`\n\n"
        f"Direct solar entering zone [W]: `{outputs['shortwave_distribution']['direct_solar_entering_zone_w']}`\n\n"
        f"Diffuse solar entering zone [W]: `{outputs['shortwave_distribution']['diffuse_solar_entering_zone_w']}`\n\n"
        f"Solar-to-air heat flow [W]: `{outputs['shortwave_distribution']['solar_to_air_heat_flow_w']}`\n\n"
        f"Distribution-factor sum: `{outputs['shortwave_distribution']['distribution_factor_sum']}`\n\n"
        f"Unknown labels: `{', '.join(outputs['unknown_labels'])}`\n\n"
        f"Solved temperatures [degC]: `{outputs['temperatures_c']}`\n\n"
        f"Maximum absolute row residual: `{outputs['max_abs_residual']}`\n\n"
        "This run derives Formula (21) internal short-wave surface fluxes and Formula (25) solar-to-air heat flow from Formula (22)-(23) transmitted solar gains, "
        "then inserts those terms into Formula (4), Formula (3) and Formula (10). It does not derive solar geometry, shading, glazing optical properties, distribution factors or solar-loss factors.\n"
    )
    return "completed_surface_air_internal_shortwave_distribution_builder_demo", outputs, report


def _run_surface_air_derived_air_balance_terms_builder_demo_case(data: dict[str, Any]) -> tuple[str, dict[str, Any], str]:
    inputs = data["inputs"]
    surfaces = [
        InternalSurfaceBalanceInput(
            surface_index=item["surface_index"],
            area_m2=item["area_m2"],
            convective_coefficient_w_m2k=item["convective_coefficient_w_m2k"],
            additional_surface_temperature_coefficient_w_m2k=item.get("additional_surface_temperature_coefficient_w_m2k", 0.0),
            known_heat_flux_to_surface_w_m2=item.get("known_heat_flux_to_surface_w_m2", 0.0),
            source_note=item.get("source_note", ""),
        )
        for item in inputs["surface_balance_terms"]
    ]
    term_data = inputs.get("derived_air_balance_terms", {})
    load_data = term_data.get("prescribed_sensible_load")
    load_input = None
    if load_data is not None:
        load_input = PrescribedSensibleLoadInput(
            total_sensible_load_w=load_data["total_sensible_load_w"],
            convective_fraction=load_data["convective_fraction"],
            source_note=load_data.get("source_note", ""),
        )
    derived_input = DerivedAirBalanceTermsInput(
        ventilation_terms=[
            VentilationAirTermInput(
                air_specific_heat_j_kgk=item["air_specific_heat_j_kgk"],
                dry_air_density_kg_m3=item["dry_air_density_kg_m3"],
                volume_air_flow_rate_m3_s=item["volume_air_flow_rate_m3_s"],
                supply_air_temperature_c=item["supply_air_temperature_c"],
                reference_internal_air_temperature_c=item.get("reference_internal_air_temperature_c"),
                source_note=item.get("source_note", ""),
            )
            for item in term_data.get("ventilation_terms", [])
        ],
        thermal_bridge_terms=[
            ThermalBridgeAirTermInput(
                linear_bridge_lengths_m=item.get("linear_bridge_lengths_m", []),
                linear_thermal_transmittances_w_mk=item.get("linear_thermal_transmittances_w_mk", []),
                point_thermal_transmittances_w_k=item.get("point_thermal_transmittances_w_k", []),
                external_air_temperature_c=item["external_air_temperature_c"],
                reference_internal_air_temperature_c=item.get("reference_internal_air_temperature_c"),
                source_note=item.get("source_note", ""),
            )
            for item in term_data.get("thermal_bridge_terms", [])
        ],
        convective_internal_gain_w=term_data.get("convective_internal_gain_w", 0.0),
        solar_to_air_heat_flow_w=term_data.get("solar_to_air_heat_flow_w", 0.0),
        ventilated_air_layer_heat_flow_w=term_data.get("ventilated_air_layer_heat_flow_w", 0.0),
        prescribed_sensible_load=load_input,
        air_capacity_heat_flow_w=term_data.get("air_capacity_heat_flow_w", 0.0),
        source_note=term_data.get("source_note", ""),
    )
    result = build_surface_air_system_with_derived_air_balance_terms_c(
        surfaces,
        derived_input,
        inputs.get("solve", True),
    )
    payload = surface_air_derived_air_terms_build_result_to_dict(result)
    surface_air_payload = payload["surface_air_result"]
    solution = surface_air_payload.get("solution") or {}
    outputs = {
        "derived_air_terms": payload["derived_air_terms"],
        "derived_air_balance_input": payload["derived_air_balance_input"],
        "system": surface_air_payload["system"],
        "assembly_notes": surface_air_payload["assembly_notes"],
        "derived_air_notes": payload["notes"],
        "unknown_labels": (solution.get("unknown_labels") or surface_air_payload["system"]["unknown_labels"]),
        "temperatures_c": solution.get("temperatures_c"),
        "temperature_by_label": solution.get("temperature_by_label"),
        "residuals": solution.get("residuals"),
        "max_abs_residual": solution.get("max_abs_residual"),
    }
    report = (
        f"# Case run report - {data['case_id']}\n\n"
        f"Model: `{data['model']}`\n\n"
        "Status: `completed_surface_air_derived_air_balance_terms_builder_demo`\n\n"
        f"Derived known air heat-flow [W]: `{outputs['derived_air_terms']['known_heat_flow_to_air_w']}`\n\n"
        f"Derived air-temperature coefficient [W/K]: `{outputs['derived_air_terms']['additional_air_temperature_coefficient_w_k']}`\n\n"
        f"Unknown labels: `{', '.join(outputs['unknown_labels'])}`\n\n"
        f"Solved temperatures [degC]: `{outputs['temperatures_c']}`\n\n"
        f"Maximum absolute row residual: `{outputs['max_abs_residual']}`\n\n"
        "This run derives Formula (3) air-balance known and linear terms from Formula (32) ventilation, convective internal gains, "
        "Formula (25) solar-to-air heat flow, Formulae (17)-(18) thermal bridges, ventilated-air-layer heat flow and an explicit sensible-load convective split. "
        "It does not derive airflow rates, schedules, load-control solvers, solar geometry, thermal-bridge coefficients, ground coupling or multi-zone coupling.\n"
    )
    return "completed_surface_air_derived_air_balance_terms_builder_demo", outputs, report

def _run_surface_air_load_control_setpoint_solver_demo_case(data: dict[str, Any]) -> tuple[str, dict[str, Any], str]:
    inputs = data["inputs"]
    surfaces = [
        InternalSurfaceBalanceInput(
            surface_index=item["surface_index"],
            area_m2=item["area_m2"],
            convective_coefficient_w_m2k=item["convective_coefficient_w_m2k"],
            additional_surface_temperature_coefficient_w_m2k=item.get("additional_surface_temperature_coefficient_w_m2k", 0.0),
            known_heat_flux_to_surface_w_m2=item.get("known_heat_flux_to_surface_w_m2", 0.0),
            source_note=item.get("source_note", ""),
        )
        for item in inputs["surface_balance_terms"]
    ]
    air_terms = inputs.get("air_balance_terms", {})
    air_balance = AirBalanceInput(
        known_heat_flow_to_air_w=air_terms.get("known_heat_flow_to_air_w", 0.0),
        additional_air_temperature_coefficient_w_k=air_terms.get("additional_air_temperature_coefficient_w_k", 0.0),
        air_capacity_heat_flow_w=air_terms.get("air_capacity_heat_flow_w", 0.0),
        source_note=air_terms.get("source_note", ""),
    )
    control_data = inputs["load_control"]
    control_input = SensibleLoadControlInput(
        target_type=control_data["target_type"],
        setpoint_temperature_c=control_data["setpoint_temperature_c"],
        convective_fraction=control_data["convective_fraction"],
        radiative_fraction=control_data["radiative_fraction"],
        operative_air_fraction=control_data.get("operative_air_fraction"),
        minimum_sensible_load_w=control_data.get("minimum_sensible_load_w"),
        maximum_sensible_load_w=control_data.get("maximum_sensible_load_w"),
        source_note=control_data.get("source_note", ""),
    )
    result = build_surface_air_system_with_load_control_c(surfaces, air_balance, control_input)
    payload = surface_air_load_control_build_result_to_dict(result)
    surface_air_payload = payload["surface_air_result"]
    solution = surface_air_payload.get("solution") or {}
    load_control = payload["load_control"]
    outputs = {
        "load_control": load_control,
        "system": surface_air_payload["system"],
        "assembly_notes": surface_air_payload["assembly_notes"],
        "load_control_notes": payload["notes"],
        "unknown_labels": (solution.get("unknown_labels") or surface_air_payload["system"]["unknown_labels"]),
        "temperatures_c": solution.get("temperatures_c"),
        "temperature_by_label": solution.get("temperature_by_label"),
        "residuals": solution.get("residuals"),
        "max_abs_residual": solution.get("max_abs_residual"),
    }
    report = (
        f"# Case run report - {data['case_id']}\n\n"
        f"Model: `{data['model']}`\n\n"
        "Status: `completed_surface_air_load_control_setpoint_solver_demo`\n\n"
        f"Target type: `{load_control['control_input']['target_type']}`\n\n"
        f"Setpoint temperature [degC]: `{load_control['control_input']['setpoint_temperature_c']}`\n\n"
        f"Applied sensible load [W]: `{load_control['applied_sensible_load_w']}`\n\n"
        f"Limit status: `{load_control['limit_status']}`\n\n"
        f"Final target temperature [degC]: `{load_control['final_target_temperature_c']}`\n\n"
        f"Unknown labels: `{', '.join(outputs['unknown_labels'])}`\n\n"
        f"Solved temperatures [degC]: `{outputs['temperatures_c']}`\n\n"
        f"Maximum absolute row residual: `{outputs['max_abs_residual']}`\n\n"
        "This run calculates the sensible heating/cooling load required to hold an explicit air or operative-temperature setpoint by a transparent linear response-factor solve. "
        "It does not implement thermostat deadbands, HVAC equipment, nonlinear relinearization, ISO 13370 ground coupling, multi-zone coupling or BESTEST validation.\n"
    )
    return "completed_surface_air_load_control_setpoint_solver_demo", outputs, report



def _build_hourly_time_series_input_from_case(data: dict[str, Any]) -> HourlyLoadControlTimeSeriesInput:
    inputs = data["inputs"]
    capacity_data = inputs.get("air_node_capacity")
    air_capacity = None
    if capacity_data is not None:
        air_capacity = AirNodeCapacityInput(
            specific_heat_capacity_air_j_kgk=capacity_data["specific_heat_capacity_air_j_kgk"],
            dry_air_density_kg_m3=capacity_data["dry_air_density_kg_m3"],
            internal_air_volume_m3=capacity_data["internal_air_volume_m3"],
            source_note=capacity_data.get("source_note", ""),
        )
    steps = []
    for position, step_data in enumerate(inputs["time_steps"]):
        surfaces = [
            InternalSurfaceBalanceInput(
                surface_index=item["surface_index"],
                area_m2=item["area_m2"],
                convective_coefficient_w_m2k=item["convective_coefficient_w_m2k"],
                additional_surface_temperature_coefficient_w_m2k=item.get("additional_surface_temperature_coefficient_w_m2k", 0.0),
                known_heat_flux_to_surface_w_m2=item.get("known_heat_flux_to_surface_w_m2", 0.0),
                source_note=item.get("source_note", ""),
            )
            for item in step_data["surface_balance_terms"]
        ]
        air_terms = step_data.get("air_balance_terms", {})
        air_balance = AirBalanceInput(
            known_heat_flow_to_air_w=air_terms.get("known_heat_flow_to_air_w", 0.0),
            additional_air_temperature_coefficient_w_k=air_terms.get("additional_air_temperature_coefficient_w_k", 0.0),
            air_capacity_heat_flow_w=air_terms.get("air_capacity_heat_flow_w", 0.0),
            source_note=air_terms.get("source_note", ""),
        )
        control_data = step_data["load_control"]
        control_input = SensibleLoadControlInput(
            target_type=control_data["target_type"],
            setpoint_temperature_c=control_data["setpoint_temperature_c"],
            convective_fraction=control_data["convective_fraction"],
            radiative_fraction=control_data["radiative_fraction"],
            operative_air_fraction=control_data.get("operative_air_fraction"),
            minimum_sensible_load_w=control_data.get("minimum_sensible_load_w"),
            maximum_sensible_load_w=control_data.get("maximum_sensible_load_w"),
            source_note=control_data.get("source_note", ""),
        )
        steps.append(
            HourlyLoadControlTimeStepInput(
                time_index=step_data.get("time_index", position),
                timestamp=step_data.get("timestamp", ""),
                surface_inputs=surfaces,
                air_balance_input=air_balance,
                load_control_input=control_input,
                previous_air_temperature_c=step_data.get("previous_air_temperature_c"),
                role=step_data.get("role", "actual"),
                source_note=step_data.get("source_note", ""),
            )
        )
    return HourlyLoadControlTimeSeriesInput(
        time_interval_s=inputs["time_interval_s"],
        time_steps=steps,
        initialization_step_count=inputs.get("initialization_step_count", 0),
        previous_state_mode=inputs.get("previous_state_mode", "none"),
        initial_air_temperature_c=inputs.get("initial_air_temperature_c"),
        air_node_capacity=air_capacity,
        source_note=inputs.get("source_note", ""),
    )


def _run_hourly_load_control_time_series_driver_demo_case(data: dict[str, Any]) -> tuple[str, dict[str, Any], str]:
    series_input = _build_hourly_time_series_input_from_case(data)
    result = run_hourly_load_control_time_series_c(series_input)
    payload = hourly_time_series_result_to_dict(result)
    actual_loads = [item["applied_sensible_load_w"] for item in payload["actual_time_step_results"]]
    outputs = {
        "time_series": payload,
        "actual_step_count": payload["actual_step_count"],
        "initialization_step_count": payload["initialization_step_count"],
        "actual_sensible_loads_w": actual_loads,
        "maximum_actual_sensible_load_w": max(actual_loads) if actual_loads else None,
        "minimum_actual_sensible_load_w": min(actual_loads) if actual_loads else None,
    }
    report = (
        f"# Case run report - {data['case_id']}\n\n"
        f"Model: `{data['model']}`\n\n"
        "Status: `completed_hourly_load_control_time_series_driver_demo`\n\n"
        f"Time interval [s]: `{payload['time_interval_s']}`\n\n"
        f"Previous-state mode: `{payload['previous_state_mode']}`\n\n"
        f"Initialization steps: `{payload['initialization_step_count']}`\n\n"
        f"Actual steps: `{payload['actual_step_count']}`\n\n"
        f"Actual sensible loads [W]: `{actual_loads}`\n\n"
        "This run executes the v0.12 one-step load-control solver over an hourly/subhourly sequence. "
        "Warm-up steps and previous-state air-capacity assumptions are reported explicitly. "
        "It does not derive schedules, airflow rates, full transient construction states, nonlinear controls, ISO 13370 ground coupling, multi-zone coupling or BESTEST validation.\n"
    )
    return "completed_hourly_load_control_time_series_driver_demo", outputs, report


def _run_hourly_load_control_aggregation_report_demo_case(data: dict[str, Any]) -> tuple[str, dict[str, Any], str]:
    inputs = data["inputs"]
    series_input = _build_hourly_time_series_input_from_case(data)
    series_result = run_hourly_load_control_time_series_c(series_input)
    time_series_payload = hourly_time_series_result_to_dict(series_result)
    include_initialization = bool(inputs.get("aggregation", {}).get("include_initialization_in_totals", False))
    aggregation_result = aggregate_hourly_load_control_time_series_c(series_result, include_initialization)
    aggregation_payload = hourly_load_control_aggregation_result_to_dict(aggregation_result)
    actual_loads = [item["applied_sensible_load_w"] for item in time_series_payload["actual_time_step_results"]]
    report = time_series_aggregation_report_markdown_c(data["case_id"], aggregation_result)
    report += (
        "\n## Source time-series run\n\n"
        f"- Previous-state mode: `{time_series_payload['previous_state_mode']}`\n"
        f"- Actual sensible loads [W]: `{actual_loads}`\n\n"
        "This v0.17 report integrates W to kWh using the explicit constant time interval and keeps initialization/warm-up loads auditable. "
        "It does not derive schedules, airflow rates, HVAC equipment behavior, ground coupling, multi-zone coupling or BESTEST validation.\n"
    )
    outputs = {
        "time_series": time_series_payload,
        "aggregation": aggregation_payload,
        "actual_step_count": time_series_payload["actual_step_count"],
        "initialization_step_count": time_series_payload["initialization_step_count"],
        "actual_sensible_loads_w": actual_loads,
        "actual_heating_energy_kwh": aggregation_payload["actual_period"]["heating_energy_kwh"],
        "actual_cooling_energy_kwh": aggregation_payload["actual_period"]["cooling_energy_kwh"],
        "actual_signed_energy_kwh": aggregation_payload["actual_period"]["signed_energy_kwh"],
        "reported_heating_energy_kwh": aggregation_payload["reported_totals"]["heating_energy_kwh"],
        "reported_cooling_energy_kwh": aggregation_payload["reported_totals"]["cooling_energy_kwh"],
        "peak_heating_load_w": aggregation_payload["reported_totals"]["peak_heating_load_w"],
        "peak_cooling_load_w": aggregation_payload["reported_totals"]["peak_cooling_load_w"],
    }
    return "completed_hourly_load_control_aggregation_report_demo", outputs, report


def _build_latent_moisture_time_series_input_from_case(data: dict[str, Any]) -> LatentMoistureTimeSeriesInput:
    inputs = data["inputs"]
    storage_data = inputs["storage"]
    storage = MoistureAirStorageInput(
        dry_air_density_kg_m3=storage_data["dry_air_density_kg_m3"],
        internal_air_volume_m3=storage_data["internal_air_volume_m3"],
        source_note=storage_data.get("source_note", ""),
    )
    steps = []
    for item in inputs["time_steps"]:
        steps.append(
            LatentMoistureTimeStepInput(
                time_index=item.get("time_index", len(steps)),
                timestamp=item.get("timestamp", ""),
                volume_air_flow_rate_m3_s=item["volume_air_flow_rate_m3_s"],
                supply_moisture_content_kg_kg=item["supply_moisture_content_kg_kg"],
                internal_moisture_production_kg_s=item["internal_moisture_production_kg_s"],
                moisture_absorption_kg_s=item["moisture_absorption_kg_s"],
                control_mode=item["control_mode"],
                target_internal_moisture_content_kg_kg=item.get("target_internal_moisture_content_kg_kg"),
                prescribed_moisture_load_kg_s=item.get("prescribed_moisture_load_kg_s"),
                previous_internal_moisture_content_kg_kg=item.get("previous_internal_moisture_content_kg_kg"),
                role=item.get("role", "actual"),
                source_note=item.get("source_note", ""),
            )
        )
    return LatentMoistureTimeSeriesInput(
        time_interval_s=inputs["time_interval_s"],
        storage_input=storage,
        time_steps=steps,
        initialization_step_count=inputs.get("initialization_step_count", 0),
        previous_state_mode=inputs.get("previous_state_mode", "carry_forward_solution"),
        initial_internal_moisture_content_kg_kg=inputs.get("initial_internal_moisture_content_kg_kg"),
        latent_heat_of_vaporization_j_kg=inputs.get("latent_heat_of_vaporization_j_kg", 2466000.0),
        source_note=inputs.get("source_note", ""),
    )


def _run_latent_moisture_time_series_driver_demo_case(data: dict[str, Any]) -> tuple[str, dict[str, Any], str]:
    inputs = data["inputs"]
    series_input = _build_latent_moisture_time_series_input_from_case(data)
    series_result = run_latent_moisture_time_series_c(series_input)
    time_series_payload = latent_moisture_time_series_result_to_dict(series_result)
    include_initialization = bool(inputs.get("aggregation", {}).get("include_initialization_in_totals", False))
    aggregation_result = aggregate_latent_moisture_time_series_c(series_result, include_initialization)
    aggregation_payload = latent_moisture_aggregation_result_to_dict(aggregation_result)
    actual_loads = [item["humidification_dehumidification_load_kg_s"] for item in time_series_payload["actual_time_step_results"]]
    actual_latent_loads = [item["latent_load_w"] for item in time_series_payload["actual_time_step_results"]]
    report = latent_moisture_report_markdown_c(data["case_id"], series_result, aggregation_result)
    report += (
        "\n## Source latent-moisture time-series run\n\n"
        f"- Actual moisture loads [kg/s]: `{actual_loads}`\n"
        f"- Actual latent loads [W]: `{actual_latent_loads}`\n\n"
        "This v0.17 report handles ISO 52017-1 Formulae (33)-(34) with explicit moisture setpoints or prescribed moisture loads. "
        "Absorption/desorption remains explicit input or external-reference-required; no material buffering model, relative-humidity conversion, HVAC equipment behavior, multi-zone coupling or BESTEST validation is inferred.\n"
    )
    outputs = {
        "time_series": time_series_payload,
        "aggregation": aggregation_payload,
        "actual_step_count": time_series_payload["actual_step_count"],
        "initialization_step_count": time_series_payload["initialization_step_count"],
        "actual_moisture_loads_kg_s": actual_loads,
        "actual_latent_loads_w": actual_latent_loads,
        "actual_humidification_mass_kg": aggregation_payload["actual_period"]["humidification_mass_kg"],
        "actual_dehumidification_mass_kg": aggregation_payload["actual_period"]["dehumidification_mass_kg"],
        "actual_signed_latent_energy_kwh": aggregation_payload["actual_period"]["signed_latent_energy_kwh"],
        "reported_humidification_latent_energy_kwh": aggregation_payload["reported_totals"]["humidification_latent_energy_kwh"],
        "reported_dehumidification_latent_energy_kwh": aggregation_payload["reported_totals"]["dehumidification_latent_energy_kwh"],
        "ventilation_latent_heat_actual_kwh": aggregation_payload["ventilation_latent_heat_actual_kwh"],
    }
    return "completed_latent_moisture_time_series_driver_demo", outputs, report


def _run_bestest_validation_interface_demo_case(data: dict[str, Any]) -> tuple[str, dict[str, Any], str]:
    inputs = data["inputs"]
    case_results = []
    for case_payload in inputs["validation_cases"]:
        case_input = bestest_validation_case_from_dict_c(case_payload)
        case_result = evaluate_bestest_validation_case_c(case_input)
        case_results.append(case_result)
    result_payloads = [bestest_validation_case_result_to_dict(item) for item in case_results]
    external_required_count = sum(1 for item in case_results if item.external_reference_required)
    passed_count = sum(1 for item in case_results if item.pass_fail == "pass")
    failed_count = sum(1 for item in case_results if item.pass_fail == "fail")
    overall_status = "external_reference_required" if external_required_count else ("fail" if failed_count else "pass")
    report = f"# Case run report - {data['case_id']}\n\n"
    report += f"Model: `{data['model']}`\n\n"
    report += "Status: `completed_bestest_validation_interface_demo`\n\n"
    report += f"Overall validation-interface status: `{overall_status}`\n\n"
    for item in case_results:
        report += bestest_validation_report_markdown_c(data["case_id"], item) + "\n"
    report += (
        "\nThis v0.17 interface records external BESTEST / ANSI ASHRAE 140 validation metadata, "
        "calculated values, externally supplied references, tolerances and pass/fail status. "
        "It does not invent BESTEST inputs, reference results or tolerances.\n"
    )
    outputs = {
        "validation_interface_status": overall_status,
        "validation_cases_total": len(case_results),
        "validation_cases_passed": passed_count,
        "validation_cases_failed": failed_count,
        "validation_cases_external_reference_required": external_required_count,
        "validation_cases": result_payloads,
    }
    return "completed_bestest_validation_interface_demo", outputs, report


def _run_bestest_case_template_external_data_adapter_demo_case(data: dict[str, Any], root: Path) -> tuple[str, dict[str, Any], str]:
    inputs = data["inputs"]
    case_template = bestest_case_template_from_dict_c(inputs["case_template"])
    external_file_value = inputs.get("external_reference_file")
    external_path = None
    if external_file_value is not None:
        candidate = Path(external_file_value)
        external_path = candidate if candidate.is_absolute() else root / candidate
    adapter_result = evaluate_bestest_template_with_external_data_c(
        case_template,
        inputs.get("calculated_values_by_target", {}),
        external_path,
    )
    adapter_payload = bestest_external_data_adapter_result_to_dict(adapter_result)
    report = f"# Case run report - {data['case_id']}\n\n"
    report += f"Model: `{data['model']}`\n\n"
    report += "Status: `completed_bestest_case_template_external_data_adapter_demo`\n\n"
    report += bestest_external_data_adapter_report_markdown_c(data["case_id"], adapter_result)
    report += (
        "\nThis v0.17 adapter loads a user-supplied BESTEST case template and optional external reference-result JSON/CSV file. "
        "The package includes only a fillable null-reference template and does not embed official BESTEST inputs, reference results, tolerances or acceptance criteria.\n"
    )
    outputs = {
        "adapter_status": adapter_result.adapter_status,
        "loaded_reference_target_count": adapter_result.loaded_reference_target_count,
        "missing_reference_target_ids": list(adapter_result.missing_reference_target_ids),
        "external_reference_file": str(external_path) if external_path is not None else None,
        "validation_case": adapter_payload["validation_case"],
        "validation_result": adapter_payload["validation_result"],
        "adapter_result": adapter_payload,
    }
    return "completed_bestest_case_template_external_data_adapter_demo", outputs, report

def _run_bestest_external_model_output_adapter_demo_case(data: dict[str, Any], root: Path) -> tuple[str, dict[str, Any], str]:
    inputs = data["inputs"]
    case_template = bestest_external_model_output_case_from_dict_c(inputs["case_template"])

    model_file_value = inputs.get("external_model_output_file")
    model_path = None
    if model_file_value is not None:
        candidate = Path(model_file_value)
        model_path = candidate if candidate.is_absolute() else root / candidate

    reference_file_value = inputs.get("external_reference_file")
    reference_path = None
    if reference_file_value is not None:
        candidate = Path(reference_file_value)
        reference_path = candidate if candidate.is_absolute() else root / candidate

    adapter_result = evaluate_bestest_template_with_external_model_outputs_c(
        case_template,
        model_path,
        reference_path,
    )
    adapter_payload = external_model_output_adapter_result_to_dict(adapter_result)
    report = f"# Case run report - {data['case_id']}\n\n"
    report += f"Model: `{data['model']}`\n\n"
    report += "Status: `completed_bestest_external_model_output_adapter_demo`\n\n"
    report += external_model_output_adapter_report_markdown_c(data["case_id"], adapter_result)
    report += (
        "\nThis final adapter maps a user-supplied external simulation-output JSON/CSV file into the BESTEST target template "
        "before comparison with user-supplied external reference results. The package does not run the external model, "
        "verify official BESTEST source status, or invent missing calculated values, reference results or tolerances.\n"
    )
    outputs = {
        "adapter_status": adapter_result.adapter_status,
        "loaded_model_output_count": adapter_result.loaded_model_output_count,
        "missing_model_output_target_ids": list(adapter_result.missing_model_output_target_ids),
        "unused_model_output_keys": list(adapter_result.unused_model_output_keys),
        "external_model_output_file": str(model_path) if model_path is not None else None,
        "external_reference_file": str(reference_path) if reference_path is not None else None,
        "external_reference_status": adapter_result.external_reference_adapter_result.adapter_status,
        "validation_result": adapter_payload["external_reference_adapter_result"]["validation_result"],
        "adapter_result": adapter_payload,
    }
    return "completed_bestest_external_model_output_adapter_demo", outputs, report

