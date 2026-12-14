"""Internal JSON-input validation helpers for v0.8 companion-TR validation."""
from __future__ import annotations

def _base(data: dict, model: str) -> list[str]:
    errors=[]; required={"case_id","standard","package_version","model","inputs"}; missing=sorted(required-set(data))
    if missing: errors.append("missing required properties: "+", ".join(missing))
    if data.get("standard")!='BS EN 15316-4-3:2017': errors.append("standard must be BS EN 15316-4-3:2017")
    if data.get("package_version")!='v0.8_companion_TR_validation_and_external_reference_resolution': errors.append("package_version must be v0.8_companion_TR_validation_and_external_reference_resolution")
    if data.get("model")!=model: errors.append(f"model must be {model}")
    if "inputs" in data and not isinstance(data["inputs"],dict): errors.append("inputs must be an object")
    if "case_id" in data and (not isinstance(data["case_id"],str) or not data["case_id"].strip()): errors.append("case_id must be a non-empty string")
    return errors

def _validate_minimal_case(data: dict) -> list[str]:
    errors=_base(data,"audit_only")
    if isinstance(data.get("inputs"),dict) and data["inputs"]: errors.append("audit_only inputs must be empty")
    return errors

def _validate_core_equation_case(data: dict) -> list[str]:
    errors=_base(data,"pv_monthly_smoke")
    required={"horizontal_monthly_irradiation_kwh_m2","monthly_tilt_orientation_factor","peak_power_kw","system_performance_factor","reference_irradiance_kw_m2"}
    inputs=data.get("inputs",{}) if isinstance(data.get("inputs"),dict) else {}
    miss=sorted(required-set(inputs))
    if miss: errors.append("missing input properties: "+", ".join(miss))
    if set(inputs)-required: errors.append("unexpected input properties: "+", ".join(sorted(set(inputs)-required)))
    for k in required & set(inputs):
        if not isinstance(inputs[k],(int,float)): errors.append(f"{k} must be numeric")
    return errors


def _validate_table_lookup_case(data: dict) -> list[str]:
    errors=_base(data,"table_lookup")
    inputs=data.get("inputs",{}) if isinstance(data.get("inputs"),dict) else {}
    required={"section","table_number"}
    miss=sorted(required-set(inputs))
    if miss: errors.append("missing input properties: "+", ".join(miss))
    if set(inputs)-required: errors.append("unexpected input properties: "+", ".join(sorted(set(inputs)-required)))
    if "section" in inputs and inputs["section"] not in {"main","A","B","C","F"}: errors.append("section must be one of main, A, B, C, F")
    if "table_number" in inputs and (not isinstance(inputs["table_number"],int) or inputs["table_number"]<1): errors.append("table_number must be a positive integer")
    return errors


def _validate_annex_equation_case(data: dict) -> list[str]:
    errors=_base(data,"annex_f_auxiliary_smoke")
    inputs=data.get("inputs",{}) if isinstance(data.get("inputs"),dict) else {}
    required={"motor_power_w","controller_power_w","control_mode_code"}
    miss=sorted(required-set(inputs))
    if miss: errors.append("missing input properties: "+", ".join(miss))
    if set(inputs)-required: errors.append("unexpected input properties: "+", ".join(sorted(set(inputs)-required)))
    for key in {"motor_power_w","controller_power_w"} & set(inputs):
        if not isinstance(inputs[key],(int,float)): errors.append(f"{key} must be numeric")
    if "control_mode_code" in inputs and inputs["control_mode_code"] not in {"on_off","three_or_more_steps","continuous"}: errors.append("unsupported control_mode_code")
    return errors


def _validate_v05_source_blocker_case(data: dict) -> list[str]:
    errors=_base(data,"v05_source_blocker_smoke")
    inputs=data.get("inputs",{}) if isinstance(data.get("inputs"),dict) else {}
    required={"formula_38","formula_58","auxiliary_branch","annex_f_heat_pump_f5"}
    miss=sorted(required-set(inputs))
    if miss: errors.append("missing input properties: "+", ".join(miss))
    if set(inputs)-required: errors.append("unexpected input properties: "+", ".join(sorted(set(inputs)-required)))
    for group in required & set(inputs):
        if not isinstance(inputs[group],dict): errors.append(f"{group} must be an object")
    return errors



def _validate_method3_iteration_quality_control_case(data: dict) -> list[str]:
    errors = _base(data, "method3_iteration_quality_control")
    inputs = data.get("inputs", {}) if isinstance(data.get("inputs"), dict) else {}
    required_groups = {"method3", "storage_responses", "quality_control"}
    missing = sorted(required_groups - set(inputs))
    if missing:
        errors.append("missing input properties: " + ", ".join(missing))
    if set(inputs) - required_groups:
        errors.append("unexpected input properties: " + ", ".join(sorted(set(inputs) - required_groups)))
    method3 = inputs.get("method3")
    if isinstance(method3, dict):
        required = {
            "loop_location", "heated_room_temperature_c", "outside_air_temperature_c", "solar_irradiance_w_m2",
            "collector_module_area_m2", "collector_module_count", "peak_collector_efficiency", "incidence_angle_modifier",
            "first_order_loss_w_m2k", "second_order_loss_w_m2k2", "collector_mass_flow_kg_s", "water_specific_heat_j_kgk",
            "collector_pump_power_w", "controller_power_w", "loop_heat_loss_coefficient_w_k", "calculation_interval_h",
            "previous_loop_inlet_temperature_c", "previous_storage_accepted_heat_kwh", "space_heating_demand_kwh",
        }
        miss = sorted(required - set(method3))
        if miss:
            errors.append("method3 missing properties: " + ", ".join(miss))
        if set(method3) - required:
            errors.append("method3 unexpected properties: " + ", ".join(sorted(set(method3) - required)))
        if method3.get("loop_location") not in {"HS", "NHS", "OUT"}:
            errors.append("method3 loop_location must be HS, NHS, or OUT")
        for key in required - {"loop_location"}:
            if key in method3 and (isinstance(method3[key], bool) or not isinstance(method3[key], (int, float))):
                errors.append(f"method3 {key} must be numeric")
        if method3.get("calculation_interval_h") != 1:
            errors.append("method3 calculation_interval_h must be 1")
    elif "method3" in inputs:
        errors.append("method3 must be an object")
    responses = inputs.get("storage_responses")
    if isinstance(responses, list):
        if len(responses) != 4:
            errors.append("storage_responses must contain exactly four responses")
        rr = {"storage_bottom_temperature_c", "collector_loop_inlet_temperature_c", "accepted_storage_heat_kwh"}
        for i, response in enumerate(responses):
            if not isinstance(response, dict):
                errors.append(f"storage_responses[{i}] must be an object")
                continue
            miss = sorted(rr - set(response))
            if miss:
                errors.append(f"storage_responses[{i}] missing: " + ", ".join(miss))
            if set(response) - rr:
                errors.append(f"storage_responses[{i}] unexpected: " + ", ".join(sorted(set(response) - rr)))
            for key in rr & set(response):
                if isinstance(response[key], bool) or not isinstance(response[key], (int, float)):
                    errors.append(f"storage_responses[{i}] {key} must be numeric")
    elif "storage_responses" in inputs:
        errors.append("storage_responses must be an array")
    quality = inputs.get("quality_control")
    if isinstance(quality, dict):
        qrequired = {"input_data", "output_data", "evidence"}
        miss = sorted(qrequired - set(quality))
        if miss:
            errors.append("quality_control missing: " + ", ".join(miss))
        if set(quality) - qrequired:
            errors.append("quality_control unexpected: " + ", ".join(sorted(set(quality) - qrequired)))
        for key in qrequired & set(quality):
            if not isinstance(quality[key], dict):
                errors.append(f"quality_control {key} must be an object")
    elif "quality_control" in inputs:
        errors.append("quality_control must be an object")
    return errors



def _validate_compliance_cross_clause_case(data: dict) -> list[str]:
    errors = _base(data, "compliance_cross_clause")
    inputs = data.get("inputs", {}) if isinstance(data.get("inputs"), dict) else {}
    required = {"method_number", "evidence"}
    missing = sorted(required - set(inputs))
    if missing:
        errors.append("missing input properties: " + ", ".join(missing))
    if set(inputs) - required:
        errors.append("unexpected input properties: " + ", ".join(sorted(set(inputs) - required)))
    method = inputs.get("method_number")
    if isinstance(method, bool) or method not in {1, 2, 3, 4, 5, 6}:
        errors.append("method_number must be an integer from 1 to 6")
    if "evidence" in inputs and not isinstance(inputs["evidence"], dict):
        errors.append("evidence must be an object")
    return errors


def _validate_companion_tr_validation_case(data: dict) -> list[str]:
    errors = _base(data, "companion_tr_validation_replay")
    inputs = data.get("inputs", {}) if isinstance(data.get("inputs"), dict) else {}
    if inputs:
        errors.append("companion_tr_validation_replay inputs must be empty; source reference data are package-traced")
    return errors
