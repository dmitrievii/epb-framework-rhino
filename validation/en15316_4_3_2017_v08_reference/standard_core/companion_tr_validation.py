"""Companion CEN/TR 15316-6-6:2017 validation-reference replay.

The Technical Report is informative and explicitly states that it contains no normative
provision. Its worked examples are used as traceable validation references; source-document
conflicts and the absence of published validation tolerances/results are preserved rather
than silently reconciled.
"""
from __future__ import annotations

import json
from pathlib import Path

from standard_core.solar_thermal_method2 import (
    backup_designated_storage_heat_loss_kwh,
    backup_storage_fraction,
    collector_loop_heat_loss_coefficient_w_m2k,
    collector_pump_auxiliary_energy_kwh,
    monthly_collector_plane_irradiance_w_m2,
    monthly_collector_pump_operation_time_h,
    solar_dedicated_storage_volume_l,
    solar_part_heat_use_kwh,
    storage_capacity_correction_factor,
    water_heating_collector_area_m2,
    water_heating_reference_temperature_c,
    water_heating_service_share,
    x_factor,
    y_factor,
)
from standard_core.solar_thermal_method3 import (
    collector_absorber_heat_input_kwh,
    collector_efficiency,
    collector_heat_output_kwh,
    collector_loop_heat_loss_kwh,
    collector_loop_heat_output_kwh,
    iterated_average_collector_temperature_c,
    method3_auxiliary_energy_kwh,
    recoverable_collector_loop_heat_loss_kwh,
    reduced_collector_temperature_difference_m2k_w,
)


def _load_reference(root_dir: str | Path) -> dict:
    return json.loads((Path(root_dir) / "data" / "companion_tr_validation_reference.json").read_text(encoding="utf-8"))


def compare_to_source_display_precision(calculated_value: float, reference_value: float, displayed_decimals: int):
    """Compare a calculated value to the printed precision of an informative TR value.

    Summary:
        Compare by rounding both values to the number of decimals visibly published in the companion Technical Report, while keeping numerical error metrics separate from any normative tolerance.

    Standard reference:
        CEN/TR 15316-6-6:2017, Clause 8 worked examples; the report supplies displayed reference values but Clause 12 supplies no validation-test results or tolerance.

    Parameters:
        calculated_value: Value produced by the BS EN 15316-4-3 implementation. Unit: caller/reference dependent.
        reference_value: Numeric value printed in the companion Technical Report. Unit: same quantity as calculated_value.
        displayed_decimals: Number of visible decimal places used for the source comparison. Unit: integer count.

    Returns:
        dict with calculated/reference values, absolute/relative error, rounded values, display-precision match, and no normative tolerance.

    Assumptions:
        displayed_decimals is taken from the visible source presentation for the compared value; it is not interpreted as a normative measurement uncertainty.

    Sign convention:
        Signed differences are calculated as calculated minus reference; absolute_error is non-negative.

    Unit convention:
        Error values retain the unit of the compared quantity; relative error is dimensionless when the reference is non-zero.

    Applicability:
        Informative replay of CEN/TR 15316-6-6:2017 worked-example values only.

    Limitations:
        A match to printed precision is software replay evidence, not a source-defined acceptance tolerance or normative validation pass.

    Raises:
        ValueError: If displayed_decimals is negative or any numeric argument is boolean/non-numeric.

    Examples:
        >>> compare_to_source_display_precision(1.234, 1.23, 2)["display_precision_match"]
        True

    Tests:
        Normal, boundary, sign, mismatch, and invalid-decimal cases are tested in tests/test_companion_tr_validation_v08.py.

    Implementation notes:
        tolerance is always reported as None because CEN/TR 15316-6-6:2017 Clause 12 gives no validation results and no numerical acceptance tolerance.
    """
    for value, name in [(calculated_value, "calculated_value"), (reference_value, "reference_value")]:
        if isinstance(value, bool) or not isinstance(value, (int, float)):
            raise ValueError(f"{name} must be numeric")
    if isinstance(displayed_decimals, bool) or not isinstance(displayed_decimals, int) or displayed_decimals < 0:
        raise ValueError("displayed_decimals must be a non-negative integer")
    calculated = float(calculated_value)
    reference = float(reference_value)
    signed_error = calculated - reference
    absolute_error = abs(signed_error)
    relative_error = None if reference == 0 else absolute_error / abs(reference)
    rounded_calculated = round(calculated, displayed_decimals)
    rounded_reference = round(reference, displayed_decimals)
    return {
        "calculated_value": calculated,
        "reference_value": reference,
        "signed_error": signed_error,
        "absolute_error": absolute_error,
        "relative_error": relative_error,
        "displayed_decimals": displayed_decimals,
        "rounded_calculated": rounded_calculated,
        "rounded_reference": rounded_reference,
        "display_precision_match": rounded_calculated == rounded_reference,
        "tolerance": None,
        "normative_acceptance_claimed": False,
    }


def replay_companion_tr_method2_example(example_id: str, root_dir: str | Path = "."):
    """Replay source-visible Method 2 quantities for one companion-TR example.

    Summary:
        Recalculate selected final-standard Method 2 quantities from the inputs printed in CEN/TR 15316-6-6 Tables 7 or 8 and compare them with the corresponding printed reference values without inventing hidden spreadsheet precision or tolerances.

    Standard reference:
        CEN/TR 15316-6-6:2017, 8.1.2.1 Table 7 and 8.1.2.2 Table 8; compared final-standard equations include (14), (15), (16), (29)-(35), (44)-(45).

    Parameters:
        example_id: Reference example key, either example_1 or example_2. Unit: identifier.
        root_dir: Package root containing data/companion_tr_validation_reference.json. Unit: path/no physical unit.

    Returns:
        dict containing calculated values, source references, per-value error/display comparisons, match counts, and explicit cross-document conflicts.

    Assumptions:
        Only inputs visibly available in the Technical Report and package-traced final-standard/default data are used. Hidden spreadsheet precision is unavailable and not reconstructed.

    Sign convention:
        Standard equation sign conventions are retained; signed comparison error is calculated minus reference.

    Unit convention:
        Uses the unit-explicit public Method 2 equation functions; no implicit unit conversion beyond those functions is introduced.

    Applicability:
        Companion-TR validation-reference replay for solar-thermal Method 2 monthly examples only.

    Limitations:
        The report is informative, Table 7/8 expose cross-document inconsistencies, the accompanying .xlsm file is not supplied, and Clause 12 gives no validation tolerance/results.

    Raises:
        ValueError: If example_id is not example_1 or example_2.

    Examples:
        >>> replay_companion_tr_method2_example("example_1")["method_number"]
        2

    Tests:
        Method 2 source-visible matches and expected final-standard/TR conflicts are tested in tests/test_companion_tr_validation_v08.py.

    Implementation notes:
        The replay deliberately derives Vsto;sol using final Formula (30) rather than trusting the conflicting printed Vsto;sol cell, then separately reports that source-cell discrepancy.
    """
    data = _load_reference(root_dir)
    examples = data["method2"]["examples"]
    if example_id not in examples:
        raise ValueError("example_id must be example_1 or example_2")
    ex = examples[example_id]
    common = data["method2"]["common_input"]
    monthly = data["common_monthly"]
    refs = ex["reference_values"]

    use_share = water_heating_service_share(monthly["water_heating_use_kwh"][0], 0.0, water_heating_only=True)
    area = water_heating_collector_area_m2(use_share, common["collector_module_area_m2"], common["collector_module_count"])
    backup_fraction_value = backup_storage_fraction(ex["backup_storage_volume_l"], common["backup_control_factor"], ex["total_storage_volume_l"])
    solar_storage_volume = solar_dedicated_storage_volume_l(ex["layout"], ex["total_storage_volume_l"], backup_fraction_value)
    f_sto = storage_capacity_correction_factor(area, solar_storage_volume)
    h_loop = collector_loop_heat_loss_coefficient_w_m2k(common["first_order_loss_w_m2k"], common["second_order_loss_w_m2k2"], common["piping_heat_loss_coefficient_w_k"], area)

    irradiance_calc=[]; backup_losses=[]; x_values=[]; y_values=[]; aux_values=[]
    for tci, irr, te, q_use in zip(monthly["calculation_interval_h"], monthly["collector_plane_irradiance_w_m2"], monthly["outside_air_temperature_c"], monthly["water_heating_use_kwh"]):
        irradiance_calc.append(monthly_collector_plane_irradiance_w_m2(irr, common["collector_orientation_factor"]))
        q_bu_st = backup_designated_storage_heat_loss_kwh(common["storage_heat_loss_coefficient_w_k"], ex["total_storage_volume_l"], solar_storage_volume, ex["backup_set_temperature_c"], common["heated_room_temperature_c"], tci)
        backup_losses.append(q_bu_st)
        q_sol_ls_us = solar_part_heat_use_kwh(q_use, q_bu_st)
        theta_ref = water_heating_reference_temperature_c(common["service_temperature_c"], common["cold_water_temperature_c"], te)
        x_values.append(x_factor(area, h_loop, common["collector_loop_efficiency"], theta_ref, te, f_sto, tci, q_sol_ls_us))
        y_values.append(y_factor(area, common["incidence_angle_modifier"], common["peak_collector_efficiency"], common["collector_loop_efficiency"], irr, tci, q_sol_ls_us))
        tau_m = monthly_collector_pump_operation_time_h(common["annual_pump_operation_time_h"], irr, sum(monthly["collector_plane_irradiance_w_m2"]))
        aux_values.append(collector_pump_auxiliary_energy_kwh(common["collector_pump_power_w"], tau_m))

    comparisons=[]
    def add(label, formula, calc, ref, decimals, unit):
        c=compare_to_source_display_precision(calc,ref,decimals); c.update({"quantity":label,"final_standard_formula":formula,"unit":unit}); comparisons.append(c)
    add("collector_area", "(16)", area, refs["collector_area_m2"], 1, "m2")
    add("solar_storage_volume", "(30)", solar_storage_volume, ex["printed_solar_storage_volume_l"], 0, "l")
    add("storage_capacity_correction_factor", "(29)", f_sto, refs["storage_capacity_correction_factor"], 2, "1")
    add("collector_loop_heat_loss_coefficient", "(34)", h_loop, refs["collector_loop_heat_loss_coefficient"], 2, "W/(m2 K)")
    for idx, month in enumerate(monthly["months"]):
        add(f"{month}.backup_storage_heat_loss", "(32)", backup_losses[idx], refs["backup_storage_heat_loss_kwh"][idx], 1, "kWh")
        add(f"{month}.X", "(33)", x_values[idx], refs["x_factor"][idx], 2, "1")
        add(f"{month}.Y", "(35)", y_values[idx], refs["y_factor"][idx], 2, "1")
        add(f"{month}.solar_auxiliary_energy", "(44)/(45)", aux_values[idx], refs["solar_auxiliary_energy_kwh"][idx], 1, "kWh")
    matches=sum(c["display_precision_match"] for c in comparisons)
    return {
        "case_id": f"TR-M2-{example_id.upper()}",
        "method_number": 2,
        "reference": ex["reference"],
        "input": {**common, **{k:ex[k] for k in ["layout","total_storage_volume_l","backup_storage_volume_l","printed_solar_storage_volume_l","backup_set_temperature_c"]}},
        "calculated_values": {"collector_area_m2":area,"backup_storage_fraction":backup_fraction_value,"solar_storage_volume_l":solar_storage_volume,"storage_capacity_correction_factor":f_sto,"collector_loop_heat_loss_coefficient_w_m2k":h_loop,"backup_storage_heat_loss_kwh":backup_losses,"x_factor":x_values,"y_factor":y_values,"solar_auxiliary_energy_kwh":aux_values},
        "reference_values": refs,
        "errors": comparisons,
        "tolerance": None,
        "pass_fail": "NOT_ASSESSED_NO_SOURCE_TOLERANCE",
        "software_replay_status": "PARTIAL_MATCH_WITH_CROSS_DOCUMENT_CONFLICTS" if matches != len(comparisons) else "MATCH_TO_ALL_PRINTED_PRECISION_CHECKS",
        "display_precision_matches": matches,
        "display_precision_checks": len(comparisons),
        "comments": "Printed-precision matching is software replay evidence only. The TR is informative, Clause 12 gives no validation results/tolerance, and hidden spreadsheet precision is unavailable.",
    }


def replay_companion_tr_method3_example(root_dir: str | Path = "."):
    """Replay source-visible final-row Method 3 quantities from companion-TR Table 9.

    Summary:
        Recalculate Formulae (52)-(57), (59)-(61) for the final rows of Table 9 and expose the auxiliary-energy branch/unit conflict and Formula (58) dimensional issue without changing the core final-standard implementation.

    Standard reference:
        CEN/TR 15316-6-6:2017, 8.1.3.1 Table 9, printed pp. 28-29 / PDF pp. 30-31; final EN 15316-4-3:2017 Formulae (52)-(61).

    Parameters:
        root_dir: Package root containing data/companion_tr_validation_reference.json. Unit: path/no physical unit.

    Returns:
        dict containing row-level comparisons, Formula (58) transition diagnostics, error metrics, and source-conflict indicators.

    Assumptions:
        Water specific heat 4180 J/(kg K) is used as the validation-reference replay value for the Formula (58) diagnostic; Formulae (52)-(57) and (61) do not depend on that choice.

    Sign convention:
        Signed loop losses in Table 9 are retained; recoverable loss uses a positive non-zero space-heating-demand marker so Formula (61) returns the signed loop loss.

    Unit convention:
        Core functions use kWh with explicit W h/1000 normalization. The TR auxiliary column is preserved exactly as numerically printed even though it is labelled kWh.

    Applicability:
        Informative Method 3 worked-example replay only; it does not replace the external EN 15316-5 storage model.

    Limitations:
        The Technical Report does not provide the accompanying spreadsheet, hidden precision, a complete storage algorithm, or a validation tolerance/result. Formula (58) transitions therefore remain diagnostic rather than acceptance tests.

    Raises:
        FileNotFoundError: If the validation-reference data file is absent.

    Examples:
        >>> replay_companion_tr_method3_example()["method_number"]
        3

    Tests:
        Formula (52)-(57)/(61) printed-precision replay and the Formula (59)/(60) branch/unit conflict are tested in tests/test_companion_tr_validation_v08.py.

    Implementation notes:
        Auxiliary-energy mismatches are expected: the TR table applies pump+controller when loop output is positive and controller-only when it is zero, while the final standard text states the opposite condition; its numeric magnitudes also omit kWh conversion.
    """
    data=_load_reference(root_dir)
    m3=data["method3"]; p=m3["product_system_process"]
    comparisons=[]; rows_out=[]
    def add(step,label,formula,calc,ref,decimals,unit):
        c=compare_to_source_display_precision(calc,ref,decimals); c.update({"step":step,"quantity":label,"final_standard_formula":formula,"unit":unit}); comparisons.append(c); return c
    for row in m3["final_rows"]:
        step=row["step"]; I=row["solar_irradiance_w_m2"]
        tstar=reduced_collector_temperature_difference_m2k_w(row["average_collector_c"],row["outside_c"],I)
        eta=collector_efficiency(p["peak_collector_efficiency"],p["incidence_angle_modifier"],p["first_order_loss_w_m2k"],p["second_order_loss_w_m2k2"],tstar,I)
        qgen=collector_absorber_heat_input_kwh(p["peak_collector_efficiency"],I,p["collector_area_m2"],p["calculation_interval_h"])
        qout=collector_heat_output_kwh(eta,I,p["collector_area_m2"],p["calculation_interval_h"])
        qloss=collector_loop_heat_loss_kwh(p["loop_heat_loss_coefficient_w_k"],row["average_collector_c"],p["loop_ambient_temperature_c"],p["calculation_interval_h"])
        qloop=collector_loop_heat_output_kwh(qout,qloss,p["collector_pump_power_w"],p["calculation_interval_h"])
        aux=method3_auxiliary_energy_kwh(qloop,p["controller_power_w"],p["collector_pump_power_w"],p["calculation_interval_h"])
        rbl=recoverable_collector_loop_heat_loss_kwh(qloss,1.0)
        row_comp=[
            add(step,"T_star","(53)",tstar,row["t_star"],3,"m2 K/W"),
            add(step,"collector_efficiency","(52)",eta,row["eta"],3,"1"),
            add(step,"collector_absorber_heat","(54)",qgen,row["q_gen_kwh"],3,"kWh"),
            add(step,"collector_heat_output","(55)",qout,row["q_col_out_kwh"],3,"kWh"),
            add(step,"collector_loop_heat_loss","(56)",qloss,row["q_loop_loss_kwh"],3,"kWh"),
            add(step,"collector_loop_heat_output","(57)",qloop,row["q_loop_out_kwh"],3,"kWh"),
            add(step,"auxiliary_energy","(59)/(60)",aux,row["aux_numeric_labeled_kwh"],2,"kWh as labelled by TR"),
            add(step,"recoverable_loop_loss","(61)",rbl,row["recoverable_kwh"],2,"kWh"),
        ]
        rows_out.append({"step":step,"calculated":{"T_star":tstar,"eta":eta,"q_gen_kwh":qgen,"q_col_out_kwh":qout,"q_loop_loss_kwh":qloss,"q_loop_out_kwh":qloop,"auxiliary_energy_kwh":aux,"recoverable_kwh":rbl},"reference":row,"display_precision_matches":sum(x["display_precision_match"] for x in row_comp),"checks":len(row_comp)})
    transitions=[]
    for tr in m3["formula_58_transition_samples"]:
        normalized=iterated_average_collector_temperature_c(tr["previous_hour_loop_inlet_c"],tr["current_loop_inlet_c"],tr["loop_output_kwh"],p["collector_mass_flow_kg_s"],p["water_specific_heat_j_kgk_for_replay"])
        literal=(tr["previous_hour_loop_inlet_c"]+tr["current_loop_inlet_c"])/2.0 + tr["loop_output_kwh"]/(p["collector_mass_flow_kg_s"]*p["water_specific_heat_j_kgk_for_replay"]*2.0)
        transitions.append({**tr,"unit_normalized_value_c":normalized,"source_literal_numeric_value_c":literal,"unit_normalized_absolute_error_c":abs(normalized-tr["next_printed_average_collector_c"]),"source_literal_numeric_absolute_error_c":abs(literal-tr["next_printed_average_collector_c"]),"tolerance":None,"pass_fail":"NOT_ASSESSED_NO_SOURCE_TOLERANCE"})
    matches=sum(c["display_precision_match"] for c in comparisons)
    non_aux=[c for c in comparisons if c["quantity"]!="auxiliary_energy"]
    return {
        "case_id":"TR-M3-EXAMPLE-1",
        "method_number":3,
        "reference":m3["reference"],
        "input":p,
        "calculated_values":{"rows":rows_out,"formula_58_transition_diagnostics":transitions},
        "reference_values":{"final_rows":m3["final_rows"]},
        "errors":comparisons,
        "tolerance":None,
        "pass_fail":"NOT_ASSESSED_NO_SOURCE_TOLERANCE",
        "software_replay_status":"CORE_FORMULAE_MOSTLY_MATCH_PRINTED_PRECISION_WITH_AUXILIARY_BRANCH_UNIT_CONFLICT",
        "display_precision_matches":matches,
        "display_precision_checks":len(comparisons),
        "non_auxiliary_display_precision_matches":sum(c["display_precision_match"] for c in non_aux),
        "non_auxiliary_display_precision_checks":len(non_aux),
        "comments":"Formulae (52)-(57) and (61) substantially replay the visible Table 9 values. Auxiliary Formulae (59)/(60) conflict in both branch direction and unit magnitude; Formula (58) remains diagnostically ambiguous without the spreadsheet/hidden precision.",
    }


def run_companion_tr_validation(root_dir: str | Path = "."):
    """Run and write the v0.8 companion-TR validation-reference audit.

    Summary:
        Replay the two Method 2 worked examples and the Method 3 Table 9 reference, preserve source conflicts, and write machine-readable/human-readable validation reports without claiming a normative pass where the source provides no tolerance/results.

    Standard reference:
        BS EN 15316-4-3:2017 Clause 7.1.2-7.1.3 and CEN/TR 15316-6-6:2017 Clauses 8, 11, 12 and 13.

    Parameters:
        root_dir: Package root used to load validation-reference data and write reports. Unit: path/no physical unit.

    Returns:
        dict containing the companion source identity/status, three replay cases, explicit source conflicts, remaining external spreadsheet dependency, and overall validation-reference status.

    Assumptions:
        The supplied companion TR PDF is the intended 2017 Technical Report accompanying EN 15316-4-3:2017; its PDF binary is not redistributed in the package.

    Sign convention:
        Delegates to the implemented equation sign conventions and reports signed comparison errors.

    Unit convention:
        Core equation units are preserved; source-labelled Method 3 auxiliary values are also retained verbatim for conflict analysis.

    Applicability:
        v0.8 companion-validation phase for BS EN 15316-4-3:2017 Methods 2 and 3.

    Limitations:
        Clause 12 says no validation-test results are available, no numerical tolerance is published, and the three .xlsm spreadsheets listed in Clause 11 are not supplied; therefore overall normative pass/fail is not assessed.

    Raises:
        FileNotFoundError: If package reference data or report directories cannot be accessed.

    Examples:
        >>> run_companion_tr_validation('.')["status"]
        'COMPANION_TR_REFERENCE_REPLAYED_SOURCE_CONFLICTS_NO_NORMATIVE_TOLERANCE'

    Tests:
        Full report structure, source identities, replay invariants, no-invented-tolerance rules, and source-conflict retention are tested in tests/test_companion_tr_validation_v08.py and tests/test_validation_examples.py.

    Implementation notes:
        The external Technical Report reference itself is resolved in v0.8. The accompanying spreadsheets remain a separate external dependency needed to investigate hidden precision and cross-document conflicts.
    """
    root=Path(root_dir)
    data=_load_reference(root)
    cases=[replay_companion_tr_method2_example("example_1",root),replay_companion_tr_method2_example("example_2",root),replay_companion_tr_method3_example(root)]
    report={
        "standard":"BS EN 15316-4-3:2017",
        "package_version":"v0.8_companion_TR_validation_and_external_reference_resolution",
        "companion_source":data["source"],
        "status":"COMPANION_TR_REFERENCE_REPLAYED_SOURCE_CONFLICTS_NO_NORMATIVE_TOLERANCE",
        "source_normative_status":"informative; the Technical Report explicitly contains no normative provision",
        "source_validation_results_clause_12":data["tr_clause_12_validation_results"],
        "cases":cases,
        "cross_document_conflicts":data["cross_document_conflicts"],
        "semantic_formula_crosswalk_notes":data["semantic_formula_crosswalk_notes"],
        "remaining_external_dependencies":["CEN/TR 15316-6-6 Clause 11 accompanying spreadsheets: EN 15316-4-3 method 1.xlsm, method 2.xlsm, and method 3.xlsm are not supplied.","EN 15316-5 storage-module physics remains external to Method 3.","Normative Annex A national/application choices remain caller/national inputs.","Published EN 15316-4-3 Annex B Table B.2 missing worst-case a1 cell remains unresolved."],
        "comments":"Worked examples are now local validation references. Because the Technical Report itself provides no validation-test results or acceptance tolerance and contains cross-document conflicts with the final standard, pass_fail remains NOT_ASSESSED_NO_SOURCE_TOLERANCE for each case.",
    }
    reports=root/"reports"; reports.mkdir(exist_ok=True)
    (reports/"validation_report.json").write_text(json.dumps(report,indent=2,ensure_ascii=False)+"\n",encoding="utf-8")
    md=[
      "# Validation Report — v0.8 companion TR replay","",
      "Standard: **BS EN 15316-4-3:2017**","",
      "Companion source: **PD CEN/TR 15316-6-6:2017 / CEN/TR 15316-6-6:2017**","",
      f"Status: **{report['status']}**","",
      "The Technical Report is informative and explicitly contains no normative provision. Clause 12 states that no validation-test results are available; no numerical acceptance tolerance is therefore invented.","",
      "## Replay cases","",
    ]
    for case in cases:
        md += [f"### {case['case_id']}","",f"Reference: {case['reference']}","",f"Pass/fail: **{case['pass_fail']}**","",f"Software replay status: **{case['software_replay_status']}**","",f"Printed-precision matches: {case['display_precision_matches']} / {case['display_precision_checks']}","",case['comments'],""]
    md += ["## Cross-document conflicts",""]+[f"- **{x['id']}** — {x['description']}" for x in report['cross_document_conflicts']]+["","## Remaining external dependencies",""]+[f"- {x}" for x in report['remaining_external_dependencies']]+[""]
    (reports/"validation_report.md").write_text("\n".join(md),encoding="utf-8")
    return report
