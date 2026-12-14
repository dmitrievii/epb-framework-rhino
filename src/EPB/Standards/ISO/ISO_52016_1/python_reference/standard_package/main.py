from __future__ import annotations

import json
from pathlib import Path

from standard_core.final_audit import write_audit_reports
from standard_core.external_validation_intake import summarize_external_validation_intake_v0_67, write_external_validation_intake_report_files
from standard_core.external_code_case600_adapter import summarize_external_code_case600_adapter_7_2, write_external_code_case600_adapter_report_files
from standard_core.external_code_case600_reference_comparison import summarize_external_code_case600_reference_comparison_v0_69, write_external_code_case600_reference_comparison_report_files
from standard_core.external_code_case600_official_input_or_excel_macro_output_details import summarize_external_code_case600_official_input_or_excel_macro_output_details_v0_70, write_external_code_case600_official_input_or_excel_macro_output_details_report_files
from standard_core.external_code_case600_excel_v3_exact_input_mapping import summarize_case600_excel_v3_to_external_code_exact_input_mapping_v0_71, write_case600_excel_v3_to_external_code_exact_input_mapping_report_files


from standard_core.excel_only_validation_policy import summarize_excel_only_validation_policy_v0_72, write_excel_only_validation_policy_report_files
from standard_core.best940_v293_single_workbook_validation import summarize_best940_v293_single_workbook_validation_v0_73, write_best940_v293_single_workbook_validation_report_files
from standard_core.best940_v293_full_solver_binding import summarize_best940_v293_full_solver_binding_v0_75, write_best940_v293_full_solver_binding_report_files
from standard_core.best940_v293_full_time_loop_execution import summarize_best940_v293_full_time_loop_execution_v0_76, write_best940_v293_full_time_loop_execution_report_files
from standard_core.best940_v293_output_details_node_temperature_comparison import summarize_best940_v293_output_details_node_temperature_comparison_v0_77, write_best940_v293_output_details_node_temperature_report_files
from standard_core.best940_v293_validation_status_hardening import summarize_best940_v293_validation_status_hardening_v0_78, write_best940_v293_validation_status_hardening_report_files
from standard_core.best600_single_workbook_route import summarize_best600_single_workbook_route_v0_79, write_best600_single_workbook_route_report_files
from standard_core.best600_v300_full_time_loop_execution import summarize_best600_v300_full_time_loop_execution_v0_80, write_best600_v300_full_time_loop_execution_report_files
from standard_core.best600_v300_output_details_node_temperature_comparison import summarize_best600_v300_output_details_node_temperature_comparison_v0_81, write_best600_v300_output_details_node_temperature_report_files
from standard_core.best600_v300_output_details_root_cause import summarize_best600_v300_output_details_root_cause_v0_82, write_best600_v300_output_details_root_cause_report_files
from standard_core.best600_v300_corrected_validation_matrix import summarize_best600_v300_corrected_validation_matrix_v0_83, write_best600_v300_corrected_validation_matrix_report_files
from standard_core.best900_validation import summarize_best900_validation_v0_84, write_best900_validation_report_files
from standard_core.best900_v230_input_binding import summarize_best900_v230_input_binding_v0_85, write_best900_v230_input_binding_report_files
from standard_core.best900_v230_clause72_time_loop_execution import summarize_best900_v230_clause72_time_loop_execution_v0_86, write_best900_v230_clause72_time_loop_execution_report_files
from standard_core.best900_v230_discrepancy_root_cause import summarize_best900_v230_discrepancy_root_cause_v0_87, write_best900_v230_discrepancy_root_cause_report_files
from standard_core.best600_best940_monthly_method_cached_validation import summarize_best600_best940_monthly_method_cached_validation_v0_88, write_best600_best940_monthly_method_cached_validation_report_files
from standard_core.validation_freeze_after_xlsm_equivalence import summarize_validation_freeze_after_hourly_and_monthly_xlsm_equivalence_v0_89, write_validation_freeze_after_hourly_and_monthly_xlsm_equivalence_report_files
from standard_core.full_standard_audit_and_preprocessor_roadmap import summarize_full_standard_audit_v0_90, write_full_standard_audit_and_preprocessor_roadmap_report_files
from standard_core.preprocessor_contracts import summarize_preprocessor_contract_schema_hardening_v0_91, write_preprocessor_contract_schema_hardening_report_files
from standard_core.preprocessor_orchestrator_stub import summarize_preprocessor_orchestrator_stub_v0_92, write_preprocessor_orchestrator_stub_report_files
from standard_core.strict_ground_element_node_mapper import summarize_strict_ground_element_node_mapper_v0_93, write_strict_ground_element_node_mapper_report_files
from standard_core.monthly_raw_input_chain_gap_audit import summarize_monthly_raw_input_chain_gap_audit_v0_94, write_monthly_raw_input_chain_gap_audit_report_files
from standard_core.monthly_preprocessor_contracts import summarize_monthly_preprocessor_contract_schema_hardening_v0_95, write_monthly_preprocessor_contract_schema_hardening_report_files
from standard_core.monthly_solver_facade_stub import summarize_monthly_solver_facade_stub_v0_95, write_monthly_solver_facade_stub_report_files
from standard_core.monthly_preprocessor_orchestrator import summarize_monthly_preprocessor_orchestrator_binding_v0_96, write_monthly_preprocessor_orchestrator_binding_report_files
PACKAGE_VERSION = "v0.96_monthly_preprocessor_orchestrator_and_contract_to_helper_binding"


def _write_validation_placeholder(root: Path) -> None:
    reports = root / "reports"
    reports.mkdir(exist_ok=True)
    data = {
        "summary": {
            "package_version": PACKAGE_VERSION,
            "status": "case600_full_year_hourly_input_route_no_final_clause72_verification_in_v0_66",
            "validation_cases_total": 0,
            "validation_cases_passed": 0,
            "validation_cases_failed": 0,
            "comments": "v0.43 includes Table 3, Table 11, Table 12, Table 20 data, Annex A/B adjacent-unconditioned-zone, spatial-temperature-averaging, thermal-coupling, and monthly-ventilation metadata, selected Clause 6.4 zoning/geometry precheck helpers, Clause 6.4.5 adjacent unconditioned-zone helper equations, Clause 6.4.6 residential spatial-average temperature helper equations, Clause 6.4.7 thermal-coupling choice/input prechecks, Annex D monthly thermal-coupling helper equations/procedures, Clause 6.6.5 monthly transmission heat-transfer helper equations, Clause 6.6.6 monthly ventilation heat-transfer helper equations, Clause 6.6.7 monthly internal heat-gain helper equations, Clause 6.6.8 monthly solar heat-gain helper equations, Clause 6.6.9 monthly internal effective heat-capacity helper equations/data, Clause 6.6.10 monthly utilization-factor helper equations, Clause 6.6.11 monthly calculation-temperature and intermittency helper equations/procedures, Clause 6.6.12 monthly overheating-indicator helper equations/procedures, Clause 6.6.13 season-length helpers, Clause 6.6.14 monthly latent humidification/dehumidification helpers, selected Clause 6.6.4 monthly core energy-need equations, and the v0.18 Clause 6.6 integrated monthly wrapper precheck the v0.19 annual monthly-loop precheck, and the v0.20 raw-zone monthly input builder plus v0.21 Annex E window/sunspace helper functions, v0.22 Annex F solar-shading helpers, v0.23 Annex G dynamic transparent-element helpers, v0.24 Clause 6.5 hourly-method scaffold helpers, v0.25 Clause 6.5.5 hourly load-control helpers, and v0.27 Clause 6.5.6 hourly zone energy-balance helpers and v0.31 Clause 6.5.9 adjacent thermally unconditioned-zone temperature helpers and v0.33 Clause 6.5.10 hourly ventilation heat-transfer/supply-temperature helpers Clause 6.5.11 hourly internal-environment capacity helpers, Clause 6.5.12 hourly internal heat-gain helpers, and Clause 6.5.13 hourly solar-gain helpers. Clause 7.2 verification cases are not yet claimed as passed; v0.62 digitizes Tables 23-26 and 28-34, but full hourly climate/solar input import, end-to-end case execution, and explicit tolerance policy remain required. v0.35 adds Clause 6.5.13 hourly solar-gain helpers for Equations (67)-(70). v0.40 adds a Clause 7.2 hourly-method verification-case scaffold and v0.41 adds Clause 7.3 alternative hourly-method validation/reporting hooks, and v0.42 adds Clause 8 compliance-check scaffold/reporting hooks and v0.43 closes the remaining Annex F/G unresolved rows, and v0.44 closes the remaining non-Annex-F/G table metadata rows and v0.45 adds the Clause 6.5 hourly solver integration plan, and v0.46 adds Clause 6.5.6.1 state-vector and node-indexing layout helpers, v0.47 adds the Matrix A / Vector B scaffold, and v0.48 adds state-vector-indexed Equation (38) zone-air row coefficients, and v0.49 adds state-vector-indexed Equation (39) element internal-surface row coefficients, and v0.50 adds state-vector-indexed Equation (40) element inside-node row coefficients and v0.51 adds state-vector-indexed Equation (41) element external-surface row coefficients, while retaining Clause 7.1 quality-control calculation-report structures/checklists and Clause 6.5.14 hourly moisture-content and latent-heat-load helpers for Equations (71)-(84) and Clause 6.5.15 key monthly data helpers for Equations (85)-(94). Clause 6.5.12 internal heat-gain helpers from v0.34 remain available."
        },
        "validation_cases": []
    }
    (reports / "validation_report.json").write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")
    (reports / "validation_report.md").write_text(
        "# Validation report — ISO 52016-1 package\n\n"
        f"Package version: `{PACKAGE_VERSION}`\n\n"
        "No runnable standard validation cases are implemented in this version. "
        "The implemented Table 3, Table 11, Table 12, Table 20 data, Annex A/B adjacent-unconditioned-zone, spatial-temperature-averaging, and thermal-coupling metadata, selected Clause 6.4 zoning/geometry helpers, Clause 6.4.5 equations, Clause 6.4.6 equations, Clause 6.4.7 prechecks, and Annex D helper equations/procedures, Clause 6.6.5 monthly transmission heat-transfer helper equations, Clause 6.6.6 monthly ventilation heat-transfer helper equations, Clause 6.6.7 monthly internal heat-gain helper equations, Clause 6.6.8 monthly solar heat-gain helper equations, Clause 6.6.9 monthly internal effective heat-capacity helper equations/data, Clause 6.6.10 monthly utilization-factor helper equations, Clause 6.6.11 monthly calculation-temperature and intermittency helper equations/procedures, Clause 6.6.12 monthly overheating-indicator helper equations/procedures, Clause 6.6.13 season-length helpers, Clause 6.6.14 monthly latent humidification/dehumidification helpers, selected Clause 6.6.4 monthly core energy-need equations, and the v0.18 Clause 6.6 integrated monthly wrapper precheck the v0.19 annual monthly-loop precheck, and the v0.20 raw-zone monthly input builder plus v0.21 Annex E window/sunspace helper functions, v0.22 Annex F solar-shading helpers, v0.23 Annex G dynamic transparent-element helpers, v0.24 Clause 6.5 hourly-method scaffold helpers, v0.25 Clause 6.5.5 hourly load-control helpers, and v0.27 Clause 6.5.6 hourly zone energy-balance helpers and v0.31 Clause 6.5.9 adjacent thermally unconditioned-zone temperature helpers and v0.33 Clause 6.5.10 hourly ventilation heat-transfer/supply-temperature helpers Clause 6.5.11 hourly internal-environment capacity helpers, Clause 6.5.12 hourly internal heat-gain helpers, and Clause 6.5.13 hourly solar-gain helpers and Clause 6.5.14 hourly moisture-content and latent-load helpers and Clause 6.5.15 key monthly-data helpers and Clause 6.5.6.1 state-vector/node-indexing helpers and Clause 6.5.6.2 Equation (38) zone-air row coefficient helpers and Equation (39) element internal-surface row coefficient helpers and Equation (40) element inside-node row coefficient helpers, Equation (41) element external-surface row coefficient helpers, and Equation (42) internal-partition external-side override row coefficient helpers, the v0.53 complete element-row-set assembler for Equations (39) to (42), and the v0.54 full Matrix A / Vector B assembly for Equation (37) rows (38) to (42) are covered by unit tests. "
        "Clause 7.2 Tables 23-26 and 28-34 are digitized as reference/input data in v0.62. Full verification remains non-claimed until the case 600 full-year input route is populated with the actual hourly climate/solar input, solver execution is completed for all six cases, and explicit tolerance policy is applied.\n",
        encoding="utf-8"
    )


def main() -> None:
    root = Path(__file__).resolve().parent
    _write_validation_placeholder(root)
    external_validation_summary = summarize_external_validation_intake_v0_67()
    write_external_validation_intake_report_files(
        external_validation_summary,
        root / "reports",
        "external_validation_intake_v0_67",
    )
    external_code_case600_summary = summarize_external_code_case600_adapter_7_2()
    write_external_code_case600_adapter_report_files(
        external_code_case600_summary,
        root / "reports",
        "external_code_case600_adapter_v0_68",
    )
    external_code_case600_reference_summary = summarize_external_code_case600_reference_comparison_v0_69()
    write_external_code_case600_reference_comparison_report_files(
        external_code_case600_reference_summary,
        root / "reports",
        "external_code_case600_reference_comparison_v0_69",
    )
    external_code_case600_v070_summary = summarize_external_code_case600_official_input_or_excel_macro_output_details_v0_70()
    write_external_code_case600_official_input_or_excel_macro_output_details_report_files(
        external_code_case600_v070_summary,
        root / "reports",
        "external_code_case600_official_input_or_excel_macro_output_details_v0_70",
    )
    external_code_case600_v071_summary = summarize_case600_excel_v3_to_external_code_exact_input_mapping_v0_71()
    write_case600_excel_v3_to_external_code_exact_input_mapping_report_files(
        external_code_case600_v071_summary,
        root / "reports",
        "external_code_case600_excel_v3_exact_input_mapping_v0_71",
    )

    best940_v073_summary = summarize_best940_v293_single_workbook_validation_v0_73()
    write_best940_v293_single_workbook_validation_report_files(
        best940_v073_summary,
        root / "reports",
        "best940_v293_single_workbook_cached_validation_v0_73",
    )

    best940_v075_summary = summarize_best940_v293_full_solver_binding_v0_75()
    write_best940_v293_full_solver_binding_report_files(
        best940_v075_summary,
        root / "reports",
        "best940_v293_full_solver_binding_v0_75",
    )


    best940_v076_summary = summarize_best940_v293_full_time_loop_execution_v0_76()
    write_best940_v293_full_time_loop_execution_report_files(
        best940_v076_summary,
        root / "reports",
        "best940_v293_full_time_loop_execution_v0_76",
    )

    best940_v077_summary = summarize_best940_v293_output_details_node_temperature_comparison_v0_77()
    write_best940_v293_output_details_node_temperature_report_files(
        best940_v077_summary,
        root / "reports",
        "best940_v293_output_details_node_temperature_comparison_v0_77",
    )

    best940_v078_summary = summarize_best940_v293_validation_status_hardening_v0_78()
    write_best940_v293_validation_status_hardening_report_files(
        best940_v078_summary,
        root / "reports",
        "best940_v293_clause72_validation_status_hardening_v0_78",
    )


    best600_v079_summary = summarize_best600_single_workbook_route_v0_79()
    write_best600_single_workbook_route_report_files(
        best600_v079_summary,
        root / "reports",
        "best600_single_workbook_route_v0_79",
    )

    best600_v080_summary = summarize_best600_v300_full_time_loop_execution_v0_80()
    write_best600_v300_full_time_loop_execution_report_files(
        best600_v080_summary,
        root / "reports",
        "best600_v300_full_time_loop_execution_v0_80",
    )

    best600_v081_summary = summarize_best600_v300_output_details_node_temperature_comparison_v0_81()
    write_best600_v300_output_details_node_temperature_report_files(
        best600_v081_summary,
        root / "reports",
        "best600_v300_output_details_node_temperature_comparison_v0_81",
    )

    best600_v082_summary = summarize_best600_v300_output_details_root_cause_v0_82()
    write_best600_v300_output_details_root_cause_report_files(
        best600_v082_summary,
        root / "reports",
        "best600_v300_output_details_root_cause_v0_82",
    )

    best600_v083_summary = summarize_best600_v300_corrected_validation_matrix_v0_83()
    write_best600_v300_corrected_validation_matrix_report_files(
        best600_v083_summary,
        root / "reports",
        "best600_v300_corrected_output_details_validation_matrix_v0_83",
    )

    best900_v084_summary = summarize_best900_validation_v0_84()
    write_best900_validation_report_files(
        best900_v084_summary,
        root,
        "best900_validation_v0_84",
    )

    best900_v085_summary = summarize_best900_v230_input_binding_v0_85()
    write_best900_v230_input_binding_report_files(
        best900_v085_summary,
        root,
        "best900_v230_input_binding_v0_85",
    )

    best900_v086_summary = summarize_best900_v230_clause72_time_loop_execution_v0_86()
    write_best900_v230_clause72_time_loop_execution_report_files(
        best900_v086_summary,
        root / "reports",
        "best900_v230_clause72_time_loop_execution_v0_86",
    )

    best900_v087_summary = summarize_best900_v230_discrepancy_root_cause_v0_87()
    write_best900_v230_discrepancy_root_cause_report_files(
        best900_v087_summary,
        root / "reports",
        "best900_v230_discrepancy_root_cause_v0_87",
    )

    monthly_v088_summary = summarize_best600_best940_monthly_method_cached_validation_v0_88()
    write_best600_best940_monthly_method_cached_validation_report_files(
        monthly_v088_summary,
        root / "reports",
        "best600_best940_monthly_method_cached_validation_v0_88",
    )

    validation_freeze_v089_summary = summarize_validation_freeze_after_hourly_and_monthly_xlsm_equivalence_v0_89()
    write_validation_freeze_after_hourly_and_monthly_xlsm_equivalence_report_files(
        validation_freeze_v089_summary,
        root / "reports",
        "validation_freeze_after_hourly_and_monthly_xlsm_equivalence_v0_89",
    )

    full_standard_audit_v090_summary = summarize_full_standard_audit_v0_90()
    write_full_standard_audit_and_preprocessor_roadmap_report_files(
        root / "reports"
    )

    preprocessor_contract_v091_summary = summarize_preprocessor_contract_schema_hardening_v0_91()
    write_preprocessor_contract_schema_hardening_report_files(
        root / "reports"
    )

    preprocessor_orchestrator_v092_summary = summarize_preprocessor_orchestrator_stub_v0_92()
    write_preprocessor_orchestrator_stub_report_files(
        root / "reports"
    )

    strict_ground_v093_summary = summarize_strict_ground_element_node_mapper_v0_93()
    write_strict_ground_element_node_mapper_report_files(
        root / "reports"
    )

    monthly_raw_v094_summary = summarize_monthly_raw_input_chain_gap_audit_v0_94()
    write_monthly_raw_input_chain_gap_audit_report_files(
        root / "reports"
    )

    monthly_contracts_v095_summary = summarize_monthly_preprocessor_contract_schema_hardening_v0_95()
    write_monthly_preprocessor_contract_schema_hardening_report_files(
        root / "reports"
    )

    monthly_facade_v095_summary = summarize_monthly_solver_facade_stub_v0_95()
    write_monthly_solver_facade_stub_report_files(
        root / "reports"
    )

    monthly_orchestrator_v096_summary = summarize_monthly_preprocessor_orchestrator_binding_v0_96()
    write_monthly_preprocessor_orchestrator_binding_report_files(
        root / "reports"
    )

    report = write_audit_reports(root)
    print("ISO 52016-1 audit package")
    print(f"Version: {PACKAGE_VERSION}")
    print(f"Equation rows: {report['equations']['total_equations']}")
    print(f"Implemented equation rows: {report['equations']['implemented_equations']}")
    print(f"Table rows: {report['tables']['total_tables']}")
    print(f"Implemented/reference data table rows: {report['tables']['implemented_tables']}")
    print(f"Unresolved equation rows: {report['equations']['unresolved_equations']}")
    print(f"Unresolved table rows: {report['tables']['unresolved_tables']}")
    print("Reports written to reports/validation_report.*, reports/external_validation_intake_v0_67.*, reports/external_code_case600_adapter_v0_68.*, reports/external_code_case600_reference_comparison_v0_69.*, reports/external_code_case600_official_input_or_excel_macro_output_details_v0_70.*, reports/external_code_case600_excel_v3_exact_input_mapping_v0_71.*, reports/excel_only_validation_policy_v0_72.*, reports/best940_v293_single_workbook_cached_validation_v0_73.*, reports/best940_v293_neutral_input_extraction_v0_74.*, reports/best940_v293_full_solver_binding_v0_75.*, reports/best940_v293_full_time_loop_execution_v0_76.*, reports/best940_v293_output_details_node_temperature_comparison_v0_77.*, reports/best940_v293_clause72_validation_status_hardening_v0_78.*, reports/best600_single_workbook_route_v0_79.*, reports/best600_v300_full_time_loop_execution_v0_80.*, reports/best600_v300_output_details_node_temperature_comparison_v0_81.*, reports/best600_v300_output_details_root_cause_v0_82.*, reports/best600_v300_corrected_output_details_validation_matrix_v0_83.*, reports/best900_validation_v0_84.*, reports/best900_v230_input_binding_v0_85.*, reports/best900_v230_clause72_time_loop_execution_v0_86.*, reports/best900_v230_discrepancy_root_cause_v0_87.*, reports/best600_best940_monthly_method_cached_validation_v0_88.*, reports/validation_freeze_after_hourly_and_monthly_xlsm_equivalence_v0_89.*, and reports/full_standard_audit_and_preprocessor_integration_roadmap_v0_90.*, reports/preprocessor_contract_schema_hardening_v0_91.*, reports/preprocessor_orchestrator_stub_v0_92.*, reports/strict_ground_element_node_mapper_v0_93.*, reports/monthly_raw_input_chain_gap_audit_v0_94.*, reports/monthly_preprocessor_contract_schema_hardening_v0_95.*, reports/monthly_solver_facade_stub_v0_95.*, reports/monthly_preprocessor_orchestrator_binding_v0_96.*, and reports/final_audit_report.*")


if __name__ == "__main__":
    main()
