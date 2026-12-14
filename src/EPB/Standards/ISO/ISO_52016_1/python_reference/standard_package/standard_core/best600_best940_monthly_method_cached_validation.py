"""Cached xlsm monthly-method validation for BEST600 v3.00 and BEST940 v2.93."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any

from .monthly_energy import (
    annual_cooling_need_kwh,
    annual_heating_need_kwh,
    monthly_cooling_need_no_long_unoccupied_period_kwh,
    monthly_heating_need_no_long_unoccupied_period_kwh,
)

DATA_FILE_NAME = "best600_best940_monthly_method_cached_validation_v088.json"


def load_best600_best940_monthly_method_cached_data_v0_88(data_dir: str | Path | None = None) -> dict[str, Any]:
    """
    Summary:
        Load the cached workbook monthly-method validation dataset for BEST600 v3.00 and BEST940 v2.93.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.4.2 and 6.6.4.3, with annual aggregation by Equations (95) and (99)
        Annex: None
        Equation/Table: Equations (95) to (101), checked against cached spreadsheet sheets Calc_H_m, Calc_C_m, and Output_m
        Audit ID: ISO52016_PROC_66_BEST600_BEST940_MONTHLY_METHOD_CACHED_DATA_V088
        Normative status: validation support dataset, not a standard equation

    Mathematical form:
        The function does not evaluate equations; it loads cached monthly inputs and outputs extracted from the spreadsheet monthly calculation sheets.

    Parameters:
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional package data directory containing the v0.88 JSON dataset.
            Valid range: Existing directory or None for the package-local data directory.
            Source: caller

    Returns:
        Type: dict[str, Any]
        Unit: mixed explicit field units
        Meaning: Source register, cached monthly intermediate values, cached monthly outputs, and annual summary targets for BEST600 and BEST940.

    Assumptions:
        - The JSON file was extracted from the uploaded macro-enabled Excel workbooks without executing VBA.
        - The cached workbook values are treated as validation evidence for spreadsheet-equivalence only.
        - The source workbooks are not redistributed in the package.

    Sign convention:
        - Monthly heating need is positive heat supplied to the zone.
        - Monthly cooling need is positive heat extracted from the zone.
        - Monthly heating heat-transfer terms may be signed where the workbook reports heat-transfer gain in heating mode.

    Unit convention:
        - Monthly and annual energy quantities are in kWh.
        - Utilization factors and heat-balance ratios are dimensionless.

    Applicability:
        - Applies to the selected BEST600 v3.00 and BEST940 v2.93 workbook routes only.

    Limitations:
        - Excel VBA is not re-executed.
        - This dataset does not validate the full raw monthly method input chain from Method_input, ClimDat_m, Input_0/Input_c, and Input_p.
        - It validates the core monthly energy-need equations and Output_m consistency using cached intermediate values.

    Raises:
        FileNotFoundError: If the package data file is missing.
        json.JSONDecodeError: If the package data file is not valid JSON.

    Examples:
        >>> data = load_best600_best940_monthly_method_cached_data_v0_88()
        >>> len(data['cases'])
        2

    Tests:
        Unit tests:
            - tests/test_best600_best940_monthly_method_cached_validation.py::test_monthly_method_cached_data_contains_two_cases
        Validation cases:
            - BEST600_v300_monthly_method_cached_xlsm
            - BEST940_v293_monthly_method_cached_xlsm

    Implementation notes:
        - The loader intentionally does not open or mutate Excel files.
        - Defaults must be explicit in the data file.
    """
    if data_dir is None:
        root = Path(__file__).resolve().parents[1]
        data_path = root / "data" / DATA_FILE_NAME
    else:
        data_path = Path(data_dir) / DATA_FILE_NAME
    return json.loads(data_path.read_text(encoding="utf-8"))


def _evaluate_case(case: dict[str, Any]) -> dict[str, Any]:
    monthly_results: list[dict[str, Any]] = []
    heating_values: list[float] = []
    cooling_values: list[float] = []
    max_monthly_heating_diff = 0.0
    max_monthly_cooling_diff = 0.0
    max_output_m_heating_diff = 0.0
    max_output_m_cooling_diff = 0.0

    for month in case["monthly_cached"]:
        h = month["heating"]
        c = month["cooling"]
        q_h = monthly_heating_need_no_long_unoccupied_period_kwh(
            h["gamma_h"],
            h["q_h_ht_kwh"],
            h["eta_h_gn"],
            h["q_h_gn_kwh"],
        )
        q_c = monthly_cooling_need_no_long_unoccupied_period_kwh(
            c["gamma_c"],
            c["q_c_gn_kwh"],
            c["eta_c_ht"],
            c["q_c_ht_kwh"],
            c["a_c_red"],
        )
        heating_values.append(q_h)
        cooling_values.append(q_c)
        heating_diff = q_h - h["q_h_nd_calc_h_m_kwh"]
        cooling_diff = q_c - c["q_c_nd_calc_c_m_kwh"]
        output_heating_diff = h["q_h_nd_calc_h_m_kwh"] - h["q_h_nd_output_m_kwh"]
        output_cooling_diff = c["q_c_nd_calc_c_m_kwh"] - c["q_c_nd_output_m_kwh"]
        max_monthly_heating_diff = max(max_monthly_heating_diff, abs(heating_diff))
        max_monthly_cooling_diff = max(max_monthly_cooling_diff, abs(cooling_diff))
        max_output_m_heating_diff = max(max_output_m_heating_diff, abs(output_heating_diff))
        max_output_m_cooling_diff = max(max_output_m_cooling_diff, abs(output_cooling_diff))
        monthly_results.append(
            {
                "month_index": month["month_index"],
                "month_label": month["month_label"],
                "heating_package_kwh": q_h,
                "heating_cached_calc_h_m_kwh": h["q_h_nd_calc_h_m_kwh"],
                "heating_difference_kwh": heating_diff,
                "cooling_package_kwh": q_c,
                "cooling_cached_calc_c_m_kwh": c["q_c_nd_calc_c_m_kwh"],
                "cooling_difference_kwh": cooling_diff,
                "output_m_heating_consistency_difference_kwh": output_heating_diff,
                "output_m_cooling_consistency_difference_kwh": output_cooling_diff,
            }
        )

    annual_h = annual_heating_need_kwh(heating_values)
    annual_c = annual_cooling_need_kwh(cooling_values)
    annual_cached_h = case["annual_cached"]["heating_calc_h_m_kwh"]
    annual_cached_c = case["annual_cached"]["cooling_calc_c_m_kwh"]
    annual_output_h = case["annual_cached"]["heating_output_m_kwh"]
    annual_output_c = case["annual_cached"]["cooling_output_m_kwh"]

    tolerance_kwh = 1.0e-6
    passed = (
        abs(annual_h - annual_cached_h) <= tolerance_kwh
        and abs(annual_c - annual_cached_c) <= tolerance_kwh
        and max_monthly_heating_diff <= tolerance_kwh
        and max_monthly_cooling_diff <= tolerance_kwh
        and abs(annual_cached_h - annual_output_h) <= tolerance_kwh
        and abs(annual_cached_c - annual_output_c) <= tolerance_kwh
        and max_output_m_heating_diff <= tolerance_kwh
        and max_output_m_cooling_diff <= tolerance_kwh
    )

    return {
        "case_id": case["case_id"],
        "source_workbook": case["source_workbook"],
        "workbook_version": case["workbook_version"],
        "status": "passed_cached_monthly_method_core_equation_and_output_m_consistency_check" if passed else "failed_cached_monthly_method_check",
        "passed": passed,
        "tolerance_kwh": tolerance_kwh,
        "monthly_values_checked": len(monthly_results) * 2,
        "annual_heating_package_kwh": annual_h,
        "annual_heating_cached_calc_h_m_kwh": annual_cached_h,
        "annual_heating_difference_kwh": annual_h - annual_cached_h,
        "annual_cooling_package_kwh": annual_c,
        "annual_cooling_cached_calc_c_m_kwh": annual_cached_c,
        "annual_cooling_difference_kwh": annual_c - annual_cached_c,
        "annual_output_m_heating_consistency_difference_kwh": annual_cached_h - annual_output_h,
        "annual_output_m_cooling_consistency_difference_kwh": annual_cached_c - annual_output_c,
        "max_monthly_heating_difference_kwh": max_monthly_heating_diff,
        "max_monthly_cooling_difference_kwh": max_monthly_cooling_diff,
        "max_output_m_heating_consistency_difference_kwh": max_output_m_heating_diff,
        "max_output_m_cooling_consistency_difference_kwh": max_output_m_cooling_diff,
        "monthly_results": monthly_results,
    }


def evaluate_best600_best940_monthly_method_cached_validation_v0_88(
    data_dir: str | Path | None = None,
) -> dict[str, Any]:
    """
    Summary:
        Recalculate monthly-method heating and cooling needs for BEST600 and BEST940 from cached spreadsheet intermediates.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.4.2 and 6.6.4.3, with annual aggregation by Equations (95) and (99)
        Annex: None
        Equation/Table: Equations (95) to (101); spreadsheet sheets Calc_H_m, Calc_C_m, and Output_m
        Audit ID: ISO52016_PROC_66_BEST600_BEST940_MONTHLY_METHOD_EVALUATION_V088
        Normative status: validation support procedure

    Mathematical form:
        For each month, Q_H_nd is recalculated from gamma_H, Q_H_ht, eta_H_gn, and Q_H_gn; Q_C_nd is recalculated from gamma_C, Q_C_gn, eta_C_ht, Q_C_ht, and a_C_red; annual values are sums over the twelve months.

    Parameters:
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional package data directory containing the v0.88 JSON dataset.
            Valid range: Existing directory or None for package-local data.
            Source: caller

    Returns:
        Type: dict[str, Any]
        Unit: mixed explicit field units
        Meaning: Case-level validation results, monthly differences, annual differences, and conservative claim gates.

    Assumptions:
        - Cached spreadsheet intermediate terms are the validation inputs.
        - Month rows have no long unoccupied period requiring a separate Clause 6.6.11.5 route.
        - Cooling reduction factors are taken from the spreadsheet Calc_C_m sheet.

    Sign convention:
        - Positive heating need means heat supplied to the zone.
        - Positive cooling need means heat extracted from the zone.
        - Signed heating heat-transfer terms are allowed when the spreadsheet reports negative heat-transfer in warm months.

    Unit convention:
        - Energy quantities are kWh.
        - Ratios and utilization factors are dimensionless.

    Applicability:
        - Applies to the selected BEST600 v3.00 and BEST940 v2.93 cached workbook monthly-method checks.

    Limitations:
        - This is not a raw-input-to-monthly-method validation from the full workbook input sheets.
        - Excel formulas and VBA are not recalculated by this package.
        - It does not replace the pending full Clause 7.2 multi-case validation.

    Raises:
        FileNotFoundError: If the package data file is missing.
        ValueError: If a monthly helper receives invalid numeric input.

    Examples:
        >>> result = evaluate_best600_best940_monthly_method_cached_validation_v0_88()
        >>> result['overall_passed']
        True

    Tests:
        Unit tests:
            - tests/test_best600_best940_monthly_method_cached_validation.py::test_monthly_method_cached_validation_passes_for_both_cases
        Validation cases:
            - BEST600_v300_monthly_method_cached_xlsm
            - BEST940_v293_monthly_method_cached_xlsm

    Implementation notes:
        - This procedure is intentionally separated from the hourly solver validation matrix.
        - Defaults must be explicit in the data file.
    """
    data = load_best600_best940_monthly_method_cached_data_v0_88(data_dir)
    cases = [_evaluate_case(case) for case in data["cases"]]
    overall_passed = all(case["passed"] for case in cases)
    return {
        "package_version": data["package_version"],
        "source_policy": data["source_policy"],
        "status": "passed_cached_monthly_method_validation_for_selected_workbooks" if overall_passed else "failed_cached_monthly_method_validation",
        "overall_passed": overall_passed,
        "cases_total": len(cases),
        "cases_passed": sum(1 for case in cases if case["passed"]),
        "cases_failed": sum(1 for case in cases if not case["passed"]),
        "claim_gates": {
            "monthly_method_cached_workbook_equivalence_claim_allowed": overall_passed,
            "raw_input_to_monthly_solver_validation_claim_allowed": False,
            "excel_vba_reexecution_claim_allowed": False,
            "final_multi_case_clause72_validation_claim_allowed": False,
            "legal_certification_claim_allowed": False,
        },
        "cases": cases,
    }


def summarize_best600_best940_monthly_method_cached_validation_v0_88(data_dir: str | Path | None = None) -> dict[str, Any]:
    """
    Summary:
        Build the v0.88 report summary for cached monthly-method workbook validation.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.4.2 and 6.6.4.3, with annual aggregation by Equations (95) and (99)
        Annex: None
        Equation/Table: Equations (95) to (101), summarized for audit reporting
        Audit ID: ISO52016_PROC_66_BEST600_BEST940_MONTHLY_METHOD_SUMMARY_V088
        Normative status: validation support report summary

    Mathematical form:
        Delegates to evaluate_best600_best940_monthly_method_cached_validation_v0_88 and returns the structured result.

    Parameters:
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional package data directory.
            Valid range: Existing directory or None.
            Source: caller

    Returns:
        Type: dict[str, Any]
        Unit: mixed explicit field units
        Meaning: Report-ready validation summary.

    Assumptions:
        - The data file and helper equations are available in the package.
        - Cached xlsm values are accepted as the current validation target.

    Sign convention:
        - Same as evaluate_best600_best940_monthly_method_cached_validation_v0_88.

    Unit convention:
        - Same as evaluate_best600_best940_monthly_method_cached_validation_v0_88.

    Applicability:
        - Applies to the v0.88 monthly-method validation report.

    Limitations:
        - Does not add any additional numerical validation beyond the evaluator.

    Raises:
        FileNotFoundError: If the data file is missing.
        ValueError: If validation inputs are invalid.

    Examples:
        >>> summarize_best600_best940_monthly_method_cached_validation_v0_88()['cases_total']
        2

    Tests:
        Unit tests:
            - tests/test_best600_best940_monthly_method_cached_validation.py::test_summary_contains_claim_gates
        Validation cases:
            - BEST600_v300_monthly_method_cached_xlsm
            - BEST940_v293_monthly_method_cached_xlsm

    Implementation notes:
        - Keep report status conservative and claim-separated.
    """
    return evaluate_best600_best940_monthly_method_cached_validation_v0_88(data_dir)


def write_best600_best940_monthly_method_cached_validation_report_files(
    summary: dict[str, Any],
    reports_dir: str | Path,
    stem: str = "best600_best940_monthly_method_cached_validation_v0_88",
) -> dict[str, str]:
    """
    Summary:
        Write JSON and Markdown reports for the v0.88 cached monthly-method validation.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.4.2 and 6.6.4.3, with annual aggregation by Equations (95) and (99)
        Annex: None
        Equation/Table: Equations (95) to (101), report output only
        Audit ID: ISO52016_PROC_66_BEST600_BEST940_MONTHLY_METHOD_REPORT_WRITER_V088
        Normative status: report writer, not a standard equation

    Mathematical form:
        No thermal equation is evaluated; the supplied summary is serialized as JSON and Markdown.

    Parameters:
        summary:
            Type: dict[str, Any]
            Unit: mixed explicit field units
            Meaning: Validation summary returned by summarize_best600_best940_monthly_method_cached_validation_v0_88.
            Valid range: Mapping with cases and claim_gates keys.
            Source: package evaluator
        reports_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Output directory for report files.
            Valid range: Writable directory path.
            Source: caller
        stem:
            Type: str
            Unit: filename stem
            Meaning: Filename stem for the generated JSON and Markdown reports.
            Valid range: Non-empty filesystem-safe string.
            Source: caller

    Returns:
        Type: dict[str, str]
        Unit: path strings
        Meaning: Paths to the written JSON and Markdown report files.

    Assumptions:
        - The supplied summary has already been validated by the evaluator.
        - Report consumers understand that cached workbook values were not recalculated by Excel.

    Sign convention:
        - Reported heating and cooling differences follow package minus cached workbook convention.

    Unit convention:
        - Reported energy differences are kWh.

    Applicability:
        - Applies to package audit reports and user-facing validation summaries.

    Limitations:
        - The Markdown report is intentionally concise and does not reproduce all monthly rows.

    Raises:
        OSError: If report files cannot be written.

    Examples:
        >>> s = summarize_best600_best940_monthly_method_cached_validation_v0_88()
        >>> paths = write_best600_best940_monthly_method_cached_validation_report_files(s, 'reports')
        >>> 'json' in paths and 'md' in paths
        True

    Tests:
        Unit tests:
            - tests/test_best600_best940_monthly_method_cached_validation.py::test_report_writer_creates_json_and_markdown
        Validation cases:
            - BEST600_v300_monthly_method_cached_xlsm
            - BEST940_v293_monthly_method_cached_xlsm

    Implementation notes:
        - The writer creates the reports directory when needed.
    """
    report_root = Path(reports_dir)
    report_root.mkdir(parents=True, exist_ok=True)
    json_path = report_root / f"{stem}.json"
    md_path = report_root / f"{stem}.md"
    json_path.write_text(json.dumps(summary, indent=2, ensure_ascii=False), encoding="utf-8")

    lines = [
        "# v0.88 BEST600/BEST940 monthly calculation method cached xlsm validation",
        "",
        f"Status: `{summary['status']}`",
        "",
        "## Claim gates",
        "",
    ]
    for key, value in summary["claim_gates"].items():
        lines.append(f"- `{key}`: `{value}`")
    lines.extend([
        "",
        "## Case results",
        "",
        "| Case | Workbook | Annual heating diff kWh | Annual cooling diff kWh | Max monthly heating diff kWh | Max monthly cooling diff kWh | Status |",
        "|---|---|---:|---:|---:|---:|---|",
    ])
    for case in summary["cases"]:
        lines.append(
            "| {case_id} | {workbook} | {dh:.12g} | {dc:.12g} | {mh:.12g} | {mc:.12g} | `{status}` |".format(
                case_id=case["case_id"],
                workbook=case["source_workbook"],
                dh=case["annual_heating_difference_kwh"],
                dc=case["annual_cooling_difference_kwh"],
                mh=case["max_monthly_heating_difference_kwh"],
                mc=case["max_monthly_cooling_difference_kwh"],
                status=case["status"],
            )
        )
    lines.extend([
        "",
        "## Scope note",
        "",
        "This validates the monthly calculation method core equations using cached `Calc_H_m`, `Calc_C_m`, and `Output_m` values. It does not execute Excel VBA and does not yet validate the full raw monthly input chain.",
    ])
    md_path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    return {"json": str(json_path), "md": str(md_path)}
