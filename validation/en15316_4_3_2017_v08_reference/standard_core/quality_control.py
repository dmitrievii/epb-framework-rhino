"""Clause 7 quality-control/reporting procedures for BS EN 15316-4-3:2017.

The module records source-required report content and performs only those deterministic
quality checks stated in Clause 7. It replays the supplied companion Technical Report examples through a separate
validation-reference layer and does not substitute missing spreadsheets, product test reports, national factor tables, or unstated tolerances.
"""
from __future__ import annotations


def check_orientation_symmetry(orientation_values: list[float], symmetric_orientation_values: list[float]):
    """Check the Clause 7 opposite/symmetrical-orientation equality sequence.

    Summary:
        Compare orientation totals first and individual values only after equal totals, exactly reflecting the order stated for photovoltaic quality checks.

    Standard reference:
        Clause 7.2.2 and 7.2.3, page 53.

    Parameters:
        orientation_values: Values for one orientation. Unit: caller/source-dependent but common across the compared series.
        symmetric_orientation_values: Values for the opposite or symmetrical orientation. Unit: same as orientation_values.

    Returns:
        dict with sums, sum_same, individual_values_checked, values_same, and pass status.

    Assumptions:
        Both sequences represent corresponding values on the same basis and in the same ordering.

    Sign convention:
        Values are compared algebraically as supplied; no absolute-value transformation is applied.

    Unit convention:
        The compared sequences must already use the same unit and basis; this helper performs no unit conversion.

    Applicability:
        Photovoltaic Method 5 optional symmetry check and Method 6 symmetry quality check under Clause 7.

    Limitations:
        The source gives no numerical tolerance. Equality is therefore exact; callers requiring a nonzero tolerance must treat it as an external criterion rather than this standard-derived check.

    Raises:
        ValueError: If either sequence is empty, lengths differ, or any value is non-numeric.

    Examples:
        >>> check_orientation_symmetry([1.0, 2.0], [1.0, 2.0])["pass"]
        True

    Tests:
        Sum-first, exact-value, failure, and invalid-input cases are registered in tests/test_method3_iteration_and_quality_control_v06.py.

    Implementation notes:
        If totals differ, individual values are deliberately not marked as checked because Clause 7 says the sum shall first be the same before each value is checked.
    """
    if not isinstance(orientation_values, list) or not isinstance(symmetric_orientation_values, list):
        raise ValueError("orientation values must be lists")
    if not orientation_values or not symmetric_orientation_values:
        raise ValueError("orientation value lists must be non-empty")
    if len(orientation_values) != len(symmetric_orientation_values):
        raise ValueError("orientation value lists must have the same length")
    for value in orientation_values + symmetric_orientation_values:
        if isinstance(value, bool) or not isinstance(value, (int, float)):
            raise ValueError("orientation values must be numeric")
    first_sum = sum(orientation_values)
    second_sum = sum(symmetric_orientation_values)
    sum_same = first_sum == second_sum
    if sum_same:
        values_same = all(a == b for a, b in zip(orientation_values, symmetric_orientation_values))
    else:
        values_same = None
    return {
        "orientation_sum": first_sum,
        "symmetric_orientation_sum": second_sum,
        "sum_same": sum_same,
        "individual_values_checked": sum_same,
        "values_same": values_same,
        "pass": bool(sum_same and values_same),
    }


def sum_hourly_energy_kwh(hourly_values_kwh: list[float]):
    """Sum hourly energy values over the supplied annual series for Method 6 quality control.

    Summary:
        Sum a non-empty sequence of hourly energy values without introducing an annual conversion factor.

    Standard reference:
        Clause 7.2.3, page 53, which requires summation over the year of hourly values for Method 6 quality control.

    Parameters:
        hourly_values_kwh: Hourly electrical-energy values to sum. Unit: kWh per supplied hourly interval.

    Returns:
        float, arithmetic sum in kWh over the supplied series.

    Assumptions:
        The supplied sequence covers the annual series intended by the caller; the source does not prescribe a fixed 8760/8784 record-count check in Clause 7.

    Sign convention:
        Values are summed algebraically as supplied; no negative-value clamp is added.

    Unit convention:
        kWh values are added directly, giving kWh for the supplied period.

    Applicability:
        Photovoltaic Method 6 annualization check in Clause 7.2.3.

    Limitations:
        This arithmetic sum alone is not a source validation benchmark and does not establish an unstated tolerance or expected reference value.

    Raises:
        ValueError: If the series is empty or contains a non-numeric value.

    Examples:
        >>> sum_hourly_energy_kwh([0.1, 0.2, 0.3])
        0.6000000000000001

    Tests:
        Normal, zero/boundary, sign, and invalid-input cases are registered in tests/test_method3_iteration_and_quality_control_v06.py.

    Implementation notes:
        The function intentionally does not require exactly 8760 values because the source clause does not state such a requirement and leap-year series may differ.
    """
    if not isinstance(hourly_values_kwh, list) or not hourly_values_kwh:
        raise ValueError("hourly_values_kwh must be a non-empty list")
    for value in hourly_values_kwh:
        if isinstance(value, bool) or not isinstance(value, (int, float)):
            raise ValueError("hourly_values_kwh must contain only numeric values")
    return sum(hourly_values_kwh)


def build_clause7_quality_control_report(method_number: int, input_data: dict, output_data: dict, evidence: dict | None = None):
    """Build a source-bounded Clause 7 quality-control report for Methods 1-6.

    Summary:
        Preserve all caller-supplied calculation inputs/outputs and evaluate the method-specific report/evidence requirements explicitly stated by Clause 7.

    Standard reference:
        Clause 7.1.1-7.2.3, page 53.

    Parameters:
        method_number: Standard method number 1 through 6. Unit: identifier/no physical unit.
        input_data: Mapping of all input values used in the calculation report. Units: source-dependent and retained by caller keys/values.
        output_data: Mapping of all output values calculated. Units: source-dependent and retained by caller keys/values.
        evidence: Optional method-specific evidence mapping, such as test-report reference, Technical Report validation evidence, factor tables, symmetry series, or hourly climate series.

    Returns:
        dict containing preserved input/output data, method-specific checks, missing external evidence, optional review requirements, and one of complete, failed, external_reference_required, or validation_reference_available_review_required status.

    Assumptions:
        input_data and output_data are the complete values actually used/calculated by the caller. Evidence is not treated as independently verified merely because it is supplied.

    Sign convention:
        No physical sign conversion is performed; series checks use algebraic values as supplied.

    Unit convention:
        This reporting layer preserves caller units. Method 6 hourly electricity annualization uses kWh arithmetic; climate-series sums retain the source unit of each supplied series.

    Applicability:
        Quality-control/reporting requirements for solar-thermal Methods 1-3 and photovoltaic Methods 4-6 in BS EN 15316-4-3:2017.

    Limitations:
        The companion Technical Report examples for Methods 2 and 3 are embedded as validation-reference data in v0.8 and can be independently replayed. Because CEN/TR 15316-6-6 Clause 12 states that no validation-test results are available and gives no tolerance, replay evidence may require source review rather than a normative pass.

    Raises:
        ValueError: If the method number is unsupported, input/output mappings are empty or invalid, or required structured evidence is malformed.

    Examples:
        >>> build_clause7_quality_control_report(3, {"input": 1}, {"output": 2})["status"]
        'external_reference_required'

    Tests:
        Method-specific report requirements and quality checks for Methods 1-6 are registered in tests/test_method3_iteration_and_quality_control_v06.py.

    Implementation notes:
        Method 1 requires an EN 12976-2 or EN 12977-2 test-report reference. Methods 2/3 accept either adjudicated pass/fail evidence or the v0.8 internally replayed companion-TR reference status; the latter remains review-required when no source tolerance exists. Method 5 symmetry is optional but direct-incidence/isotropic-diffuse checks are required; Method 6 performs annual summation plus symmetry.
    """
    if isinstance(method_number, bool) or method_number not in {1, 2, 3, 4, 5, 6}:
        raise ValueError("method_number must be an integer from 1 to 6")
    if not isinstance(input_data, dict) or not input_data:
        raise ValueError("input_data must be a non-empty dict containing all used inputs")
    if not isinstance(output_data, dict) or not output_data:
        raise ValueError("output_data must be a non-empty dict containing all calculated outputs")
    if evidence is None:
        evidence = {}
    if not isinstance(evidence, dict):
        raise ValueError("evidence must be a dict when supplied")

    checks = []
    missing_external_evidence = []
    report = {
        "standard": "BS EN 15316-4-3:2017",
        "clause": "7",
        "method_number": method_number,
        "input_data": input_data,
        "output_data": output_data,
        "checks": checks,
        "missing_external_evidence": missing_external_evidence,
    }

    checks.append({"check": "input_data_recorded", "pass": True})
    checks.append({"check": "output_data_recorded", "pass": True})

    if method_number == 1:
        ref = evidence.get("test_report_reference")
        standard = evidence.get("test_report_standard")
        ok = isinstance(ref, str) and bool(ref.strip()) and standard in {"EN 12976-2", "EN 12977-2"}
        checks.append({"check": "EN_12976_2_or_EN_12977_2_test_report_reference", "pass": ok, "reference": ref, "test_report_standard": standard})
        if not ok:
            missing_external_evidence.append("EN 12976-2 or EN 12977-2 test report reference")

    elif method_number in {2, 3}:
        tr = evidence.get("technical_report_validation")
        has_reference = isinstance(tr, dict) and isinstance(tr.get("reference"), str) and bool(tr.get("reference", "").strip())
        adjudicated = has_reference and tr.get("pass_fail") in {"pass", "fail"}
        replay_review = has_reference and tr.get("pass_fail") == "NOT_ASSESSED_NO_SOURCE_TOLERANCE"
        ok = adjudicated or replay_review
        checks.append({"check": "accompanying_technical_report_example_validation_evidence", "pass": True if adjudicated else None if replay_review else False, "evidence": tr, "reference_available": has_reference, "normative_tolerance_available": False if replay_review else None})
        if not ok:
            missing_external_evidence.append("accompanying Technical Report example-validation evidence")
        elif replay_review:
            report.setdefault("review_required", []).append("Companion TR replay is available but CEN/TR 15316-6-6 Clause 12 gives no validation results/tolerance; source conflicts require review.")

    elif method_number == 4:
        for key, label in [
            ("annual_ftlt_table", "annual ftlt table for country latitudes/building location"),
            ("annual_fperf_table", "annual fperf table for country latitudes/building location"),
            ("building_location", "building location"),
        ]:
            value = evidence.get(key)
            ok = bool(value)
            checks.append({"check": key, "pass": ok})
            if not ok:
                missing_external_evidence.append(label)

    elif method_number == 5:
        for key, label in [
            ("monthly_ftlt_table", "monthly ftlt table for country latitudes/building location"),
            ("monthly_fperf_table", "monthly fperf table for country latitudes/building location"),
            ("building_location", "building location"),
        ]:
            value = evidence.get(key)
            ok = bool(value)
            checks.append({"check": key, "pass": ok})
            if not ok:
                missing_external_evidence.append(label)
        for key in ("conversion_factors_consider_direct_incidence_angles", "conversion_factors_consider_isotropic_diffuse_radiation"):
            if key not in evidence:
                checks.append({"check": key, "pass": False})
                missing_external_evidence.append(key)
            else:
                checks.append({"check": key, "pass": evidence.get(key) is True})
        has_first = "orientation_values" in evidence
        has_second = "symmetric_orientation_values" in evidence
        if has_first != has_second:
            raise ValueError("Method 5 symmetry evidence must provide both orientation series")
        if has_first:
            symmetry = check_orientation_symmetry(evidence["orientation_values"], evidence["symmetric_orientation_values"])
            checks.append({"check": "optional_orientation_symmetry", **symmetry})

    else:
        hourly_electricity = evidence.get("hourly_electricity_output_kwh")
        climate = evidence.get("hourly_climate_data")
        if not isinstance(hourly_electricity, list) or not hourly_electricity:
            missing_external_evidence.append("hourly electricity output series for annual summation")
            checks.append({"check": "annual_hourly_electricity_summation", "pass": False})
        else:
            annual_electricity = sum_hourly_energy_kwh(hourly_electricity)
            checks.append({"check": "annual_hourly_electricity_summation", "pass": True, "annual_sum_kwh": annual_electricity, "record_count": len(hourly_electricity)})
            report["annualized_hourly_electricity_kwh"] = annual_electricity
        if not isinstance(climate, dict) or not climate:
            missing_external_evidence.append("hourly climatic input series for annual translation summation")
            checks.append({"check": "annual_hourly_climate_translation_summation", "pass": False})
        else:
            climate_sums = {}
            target_len = len(hourly_electricity) if isinstance(hourly_electricity, list) else None
            for name, series in climate.items():
                if not isinstance(series, list) or not series:
                    raise ValueError(f"hourly_climate_data[{name}] must be a non-empty list")
                if target_len is not None and len(series) != target_len:
                    raise ValueError("hourly climate and electricity series must have equal lengths")
                for value in series:
                    if isinstance(value, bool) or not isinstance(value, (int, float)):
                        raise ValueError(f"hourly_climate_data[{name}] must contain numeric values")
                climate_sums[name] = sum(series)
            checks.append({"check": "annual_hourly_climate_translation_summation", "pass": True, "record_count": len(next(iter(climate.values())))})
            report["annualized_hourly_climate_value_sums"] = climate_sums
        if "orientation_values" not in evidence or "symmetric_orientation_values" not in evidence:
            missing_external_evidence.append("opposite/symmetrical orientation value series")
            checks.append({"check": "orientation_symmetry", "pass": False})
        else:
            symmetry = check_orientation_symmetry(evidence["orientation_values"], evidence["symmetric_orientation_values"])
            checks.append({"check": "orientation_symmetry", **symmetry})

    any_failed = any(check.get("pass") is False for check in checks if check.get("check") not in {"accompanying_technical_report_example_validation_evidence"})
    if missing_external_evidence:
        status = "external_reference_required"
    elif any_failed:
        status = "failed"
    else:
        if method_number in {2, 3}:
            tr_status = evidence["technical_report_validation"]["pass_fail"]
            if tr_status == "fail":
                status = "failed"
            elif tr_status == "NOT_ASSESSED_NO_SOURCE_TOLERANCE":
                status = "validation_reference_available_review_required"
            elif any(check.get("pass") is False for check in checks):
                status = "failed"
            else:
                status = "complete"
        elif any(check.get("pass") is False for check in checks):
            status = "failed"
        else:
            status = "complete"
    report["status"] = status
    return report
