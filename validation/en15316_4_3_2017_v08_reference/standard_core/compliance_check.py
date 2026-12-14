"""Clause 8 compliance-check evidence procedures for BS EN 15316-4-3:2017.

This module implements only the evidence/check operations actually stated in Clause 8.
It does not turn the standard's qualitative wording into a numerical certification threshold.
"""
from __future__ import annotations

import math


def compare_method6_annual_orientation_irradiation(
    orientation_annual_irradiation_kwh_m2: dict[str, float],
    horizontal_annual_global_irradiation_kwh_m2: float,
):
    """Compare Method 6 annual orientation irradiation sums with horizontal global irradiation.

    Summary:
        Perform the annual comparison explicitly requested by Clause 8.2.3 and expose ratios/order-of-magnitude information without inventing a numerical acceptance threshold for the phrase "same range or order".

    Standard reference:
        Clause 8.2.3, printed page 54 (PDF page 56).

    Parameters:
        orientation_annual_irradiation_kwh_m2: Mapping from orientation identifier to annual summed irradiation. Unit: kWh/m2 over the year.
        horizontal_annual_global_irradiation_kwh_m2: Annual global irradiation on a horizontal plane. Unit: kWh/m2 over the year.

    Returns:
        dict containing the horizontal reference, each orientation value, ratio to horizontal, decimal order difference where defined, comparison_performed, and source_acceptance status.

    Assumptions:
        Caller-provided orientation values and horizontal irradiation are annual sums on a common irradiation basis. Orientation identifiers are caller labels and are not interpreted geometrically by this helper.

    Sign convention:
        Irradiation values must be non-negative; no sign inversion is performed.

    Unit convention:
        All supplied annual irradiation values use kWh/m2 on a common yearly basis. Ratios are dimensionless.

    Applicability:
        Photovoltaic Method 6 compliance-check comparison in Clause 8.2.3.

    Limitations:
        The source does not define a numerical tolerance, ratio band, or exact order-of-magnitude acceptance rule for "same range or order". Therefore this function reports the comparison but deliberately returns no standard-derived pass/fail threshold.

    Raises:
        ValueError: If the orientation mapping is empty, labels are invalid, values are non-numeric/non-finite/negative, or the horizontal value is non-numeric/non-finite/negative.

    Examples:
        >>> r = compare_method6_annual_orientation_irradiation({'south': 1100.0}, 1000.0)
        >>> r['orientations']['south']['ratio_to_horizontal']
        1.1

    Tests:
        Normal, zero/boundary, unit-ratio, sign, and invalid-input cases are registered in tests/test_compliance_and_cross_clause_audit_v07.py.

    Implementation notes:
        Decimal-order difference is diagnostic only. It is not used as a normative acceptance threshold because Clause 8.2.3 gives no numerical definition of "same range or order".
    """
    if not isinstance(orientation_annual_irradiation_kwh_m2, dict) or not orientation_annual_irradiation_kwh_m2:
        raise ValueError("orientation_annual_irradiation_kwh_m2 must be a non-empty dict")
    h = horizontal_annual_global_irradiation_kwh_m2
    if isinstance(h, bool) or not isinstance(h, (int, float)) or not math.isfinite(float(h)) or h < 0:
        raise ValueError("horizontal_annual_global_irradiation_kwh_m2 must be a finite non-negative number")
    result = {}
    for label, value in orientation_annual_irradiation_kwh_m2.items():
        if not isinstance(label, str) or not label.strip():
            raise ValueError("orientation labels must be non-empty strings")
        if isinstance(value, bool) or not isinstance(value, (int, float)) or not math.isfinite(float(value)) or value < 0:
            raise ValueError(f"orientation value for {label!r} must be a finite non-negative number")
        if h > 0:
            ratio = float(value) / float(h)
        else:
            ratio = None
        if value > 0 and h > 0:
            order_difference = abs(math.floor(math.log10(float(value))) - math.floor(math.log10(float(h))))
        elif value == 0 and h == 0:
            order_difference = 0
        else:
            order_difference = None
        result[label] = {
            "annual_irradiation_kwh_m2": float(value),
            "ratio_to_horizontal": ratio,
            "decimal_order_difference": order_difference,
        }
    return {
        "horizontal_annual_global_irradiation_kwh_m2": float(h),
        "orientations": result,
        "comparison_performed": True,
        "source_acceptance": "qualitative_same_range_or_order_not_numerically_defined",
        "standard_derived_pass_fail": None,
        "manual_qualitative_review_required": True,
    }


def build_clause8_compliance_check(method_number: int, evidence: dict | None = None):
    """Build a source-bounded Clause 8 compliance-check evidence record for Methods 1-6.

    Summary:
        Evaluate the method-specific evidence availability and comparison operations stated in Clause 8 while distinguishing source checklist completeness from certification or legal compliance.

    Standard reference:
        Clause 8.1.1-8.2.3, printed page 54 (PDF page 56).

    Parameters:
        method_number: Standard method number 1 through 6. Unit: identifier/no physical unit.
        evidence: Method-specific evidence mapping. Units: source-dependent; Method 6 annual irradiation uses kWh/m2.

    Returns:
        dict containing method-specific checks, evidence basis, missing evidence, accuracy notes, optional Method 6 irradiation comparison, and source_check_status.

    Assumptions:
        Evidence flags describe the caller's actual product/test/default-data availability. This function does not independently authenticate product labels, system test reports, or component specifications.

    Sign convention:
        No energy sign conversion is performed. Method 6 irradiation comparison requires non-negative annual irradiation values.

    Unit convention:
        Evidence is preserved in caller units except Method 6 annual irradiation comparison, whose public arguments are explicitly kWh/m2.

    Applicability:
        Clause 8 compliance-check support for solar-thermal Methods 1-3 and photovoltaic Methods 4-6.

    Limitations:
        Clause 8 uses availability/preference/accuracy wording and supplies no certification procedure or numerical acceptance threshold. Method 6's "same range or order" criterion remains a qualitative manual review after the required numerical comparison is performed.

    Raises:
        ValueError: If the method number is unsupported, evidence is not a mapping, required boolean fields have invalid types, Method 2/3 basis is unsupported, or Method 6 comparison evidence is malformed.

    Examples:
        >>> build_clause8_compliance_check(2, {'component_specification_basis': 'default'})['source_check_status']
        'complete'

    Tests:
        Method 1-6 evidence paths, missing-evidence paths, product/default priority, Method 6 comparison, and invalid-input cases are registered in tests/test_compliance_and_cross_clause_audit_v07.py.

    Implementation notes:
        For Methods 2 and 3, either source-permitted default component specifications or product-indicated component specifications can support the check; the latter is reported as the higher-accuracy basis exactly as Clause 8 states, without assigning a numerical accuracy increment.
    """
    if isinstance(method_number, bool) or method_number not in {1, 2, 3, 4, 5, 6}:
        raise ValueError("method_number must be an integer from 1 to 6")
    if evidence is None:
        evidence = {}
    if not isinstance(evidence, dict):
        raise ValueError("evidence must be a dict when supplied")

    checks = []
    missing = []
    report = {
        "standard": "BS EN 15316-4-3:2017",
        "clause": "8",
        "method_number": method_number,
        "checks": checks,
        "missing_evidence": missing,
        "legal_compliance_or_certification_claimed": False,
    }

    if method_number == 1:
        available = evidence.get("solar_system_test_results_available")
        if available is not None and not isinstance(available, bool):
            raise ValueError("solar_system_test_results_available must be boolean")
        ok = available is True
        checks.append({"check": "solar_system_test_results_available", "pass": ok})
        if not ok:
            missing.append("solar system test results")
        labelled = evidence.get("inputs_labelled_on_product")
        if labelled is not None and not isinstance(labelled, bool):
            raise ValueError("inputs_labelled_on_product must be boolean when supplied")
        checks.append({
            "check": "inputs_labelled_on_product_preference",
            "pass": labelled is True if labelled is not None else None,
            "required_for_source_check_completion": False,
        })
        report["evidence_basis"] = "system_test_results" if ok else None
        report["product_labelling_preferred"] = True

    elif method_number in {2, 3}:
        basis = evidence.get("component_specification_basis")
        if basis not in {None, "default", "product"}:
            raise ValueError("component_specification_basis must be default or product when supplied")
        ok = basis in {"default", "product"}
        checks.append({"check": "component_specification_basis_available", "pass": ok, "basis": basis})
        if not ok:
            missing.append("default or product component specifications")
        report["evidence_basis"] = basis
        report["accuracy_note"] = (
            "product-indicated component specifications: source states the compliance check gains accuracy"
            if basis == "product"
            else "default component specifications: source-permitted compliance-check basis"
            if basis == "default"
            else "no component-specification basis supplied"
        )

    else:
        key = "photovoltaic_system_test_results_available"
        available = evidence.get(key)
        if available is not None and not isinstance(available, bool):
            raise ValueError(f"{key} must be boolean")
        ok = available is True
        checks.append({"check": key, "pass": ok})
        if not ok:
            missing.append("photovoltaic system test results")
        report["evidence_basis"] = "system_test_results" if ok else None

        if method_number == 6:
            orientations = evidence.get("orientation_annual_irradiation_kwh_m2")
            horizontal = evidence.get("horizontal_annual_global_irradiation_kwh_m2")
            if orientations is None or horizontal is None:
                checks.append({"check": "annual_orientation_to_horizontal_irradiation_comparison", "pass": False})
                missing.append("annual orientation irradiation sums and annual horizontal global irradiation")
            else:
                comparison = compare_method6_annual_orientation_irradiation(orientations, horizontal)
                checks.append({
                    "check": "annual_orientation_to_horizontal_irradiation_comparison",
                    "pass": True,
                    "standard_derived_acceptance_pass_fail": None,
                })
                report["method6_irradiation_comparison"] = comparison

    if missing:
        status = "external_reference_required"
    elif method_number == 6:
        status = "complete_manual_qualitative_review_required"
    else:
        status = "complete"
    report["source_check_status"] = status
    return report
