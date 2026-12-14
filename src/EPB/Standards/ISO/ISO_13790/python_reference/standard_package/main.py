from __future__ import annotations
from pathlib import Path
import json

from iso13790.annex_j import validate_monthly_heating, validate_monthly_cooling, TABLE_J3_SIMPLE_HOURLY_RESULTS_KWH
from iso13790.audit import implementation_coverage
from iso13790.annex_c import (
    AnnexCNetwork,
    AnnexCHourInput,
    calculate_actual_load_one_hour,
    eq_65_effective_mass_area_m2,
    eq_66_internal_heat_capacity_j_k,
    IMPLEMENTED_ANNEX_C_IDS,
)
from iso13790.transmission import run_clause_8_self_checks, IMPLEMENTED_CLAUSE_8_EQUATION_IDS, IMPLEMENTED_CLAUSE_8_TABLE_IDS
from iso13790.ventilation import run_clause_9_self_checks, IMPLEMENTED_CLAUSE_9_EQUATION_IDS, IMPLEMENTED_CLAUSE_9_TABLE_IDS
from iso13790.internal_gains import run_clause_10_self_checks, IMPLEMENTED_CLAUSE_10_EQUATION_IDS, IMPLEMENTED_CLAUSE_10_TABLE_IDS
from iso13790.solar_gains import run_clause_11_self_checks, IMPLEMENTED_CLAUSE_11_EQUATION_IDS, IMPLEMENTED_CLAUSE_11_TABLE_IDS
from iso13790.indoor_conditions import run_clause_13_self_checks, IMPLEMENTED_CLAUSE_13_EQUATION_IDS, IMPLEMENTED_CLAUSE_13_TABLE_IDS
from iso13790.energy_use import run_clause_14_self_checks, IMPLEMENTED_CLAUSE_14_EQUATION_IDS, IMPLEMENTED_CLAUSE_14_TABLE_IDS
from iso13790.energy_need import run_clause_7_self_checks, IMPLEMENTED_CLAUSE_7_EQUATION_IDS, IMPLEMENTED_CLAUSE_7_TABLE_IDS
from iso13790.boundaries_zones import run_clause_6_self_checks, IMPLEMENTED_CLAUSE_6_EQUATION_IDS, IMPLEMENTED_CLAUSE_6_TABLE_IDS
from iso13790.annex_b import run_annex_b_self_checks, IMPLEMENTED_ANNEX_B_EQUATION_IDS, IMPLEMENTED_ANNEX_B_TABLE_IDS
from iso13790.annex_d import run_annex_d_self_checks, IMPLEMENTED_ANNEX_D_EQUATION_IDS, IMPLEMENTED_ANNEX_D_TABLE_IDS
from iso13790.annex_e import run_annex_e_self_checks, IMPLEMENTED_ANNEX_E_EQUATION_IDS, IMPLEMENTED_ANNEX_E_TABLE_IDS
from iso13790.annex_f import run_annex_f_self_checks, IMPLEMENTED_ANNEX_F_EQUATION_IDS, IMPLEMENTED_ANNEX_F_TABLE_IDS
from iso13790.annex_g import run_annex_g_self_checks, IMPLEMENTED_ANNEX_G_EQUATION_IDS, IMPLEMENTED_ANNEX_G_TABLE_IDS
from iso13790.annex_i import run_annex_i_self_checks, IMPLEMENTED_ANNEX_I_EQUATION_IDS, IMPLEMENTED_ANNEX_I_TABLE_IDS
from iso13790.annex_a import run_annex_a_self_checks, IMPLEMENTED_ANNEX_A_EQUATION_IDS, IMPLEMENTED_ANNEX_A_TABLE_IDS
from iso13790.reporting import run_clause_15_self_checks, IMPLEMENTED_CLAUSE_15_EQUATION_IDS, IMPLEMENTED_CLAUSE_15_TABLE_IDS
from iso13790.annex_h import run_annex_h_self_checks, IMPLEMENTED_ANNEX_H_EQUATION_IDS, IMPLEMENTED_ANNEX_H_TABLE_IDS
from iso13790.annex_k import run_annex_k_self_checks, IMPLEMENTED_ANNEX_K_EQUATION_IDS, IMPLEMENTED_ANNEX_K_TABLE_IDS
from iso13790.final_audit import write_final_audit_artifacts
from iso13790.en15265_integration import run_en15265_self_checks, en15265_integration_status
from iso13790.dynamic_parameters import (
    IMPLEMENTED_CLAUSE_12_EQUATION_IDS,
    IMPLEMENTED_CLAUSE_12_TABLE_IDS,
    TABLE_8_DYNAMIC_PARAMETER_PROCEDURE,
    TABLE_9_HEATING_REFERENCE_PARAMETERS,
    TABLE_10_COOLING_REFERENCE_PARAMETERS,
    TABLE_11_MAX_THICKNESS_M,
    TABLE_12_DEFAULT_DYNAMIC_PARAMETERS,
    calc_gain_utilization_factor_heating,
    calc_loss_utilization_factor_cooling,
    eq_55_heat_balance_ratio_heating,
    eq_56_numerical_parameter_heating,
    eq_60_heat_balance_ratio_cooling,
    eq_61_numerical_parameter_cooling,
    eq_62_building_time_constant_h,
    dynamic_parameters_5r1c_from_table12,
    monthly_heating_utilization_from_table9,
    monthly_cooling_utilization_from_table10,
)


def run_clause_12_self_checks():
    """Run deterministic checks for Clause 12 dynamic-parameter implementation."""
    gamma_h = eq_55_heat_balance_ratio_heating(50.0, 100.0)
    a_h = eq_56_numerical_parameter_heating(1.0, 30.0, 15.0)
    eta_h = calc_gain_utilization_factor_heating(gamma_h, a_h)
    gamma_c = eq_60_heat_balance_ratio_cooling(200.0, 100.0)
    a_c = eq_61_numerical_parameter_cooling(1.0, 30.0, 15.0)
    eta_c = calc_loss_utilization_factor_cooling(gamma_c, a_c)
    tau = eq_62_building_time_constant_h(3_600_000.0, 60.0, 40.0)
    defaults = dynamic_parameters_5r1c_from_table12(construction_class="heavy", area_f_m2=100.0, h_tr_op_w_k=100.0)
    heating_path = monthly_heating_utilization_from_table9(
        q_h_gn=50.0, q_h_ht=100.0, cm_j_k=3_600_000.0, h_tr_adj_w_k=60.0, h_ve_adj_w_k=40.0
    )
    cooling_path = monthly_cooling_utilization_from_table10(
        q_c_gn=200.0, q_c_ht=100.0, cm_j_k=3_600_000.0, h_tr_adj_w_k=60.0, h_ve_adj_w_k=40.0
    )
    checks = [
        {"check": "table_8_dynamic_procedure_present", "pass": TABLE_8_DYNAMIC_PARAMETER_PROCEDURE["simple_hourly"]["dynamic_parameters"] == "12.2"},
        {"check": "table_9_heating_monthly_defaults", "pass": TABLE_9_HEATING_REFERENCE_PARAMETERS["monthly"].a0 == 1.0 and TABLE_9_HEATING_REFERENCE_PARAMETERS["monthly"].tau0_h == 15.0},
        {"check": "table_10_cooling_seasonal_defaults", "pass": TABLE_10_COOLING_REFERENCE_PARAMETERS["seasonal"].a0 == 0.8 and TABLE_10_COOLING_REFERENCE_PARAMETERS["seasonal"].tau0_h == 30.0},
        {"check": "table_11_max_thickness", "pass": TABLE_11_MAX_THICKNESS_M["gain_or_loss_utilization_factor_period_of_variations_1_day"] == 0.10},
        {"check": "table_12_heavy_defaults", "pass": TABLE_12_DEFAULT_DYNAMIC_PARAMETERS["heavy"].am_simple_hourly_m2_per_m2 == 3.0},
        {"check": "eq_55_56_and_heating_eta", "pass": gamma_h == 0.5 and a_h == 3.0 and 0.0 < eta_h <= 1.0},
        {"check": "eq_60_61_and_cooling_eta", "pass": gamma_c == 2.0 and a_c == 3.0 and 0.0 < eta_c <= 1.0},
        {"check": "eq_62_time_constant", "pass": tau == 10.0},
        {"check": "table_12_to_5r1c_bundle", "pass": defaults.cm_j_k == 26_000_000.0 and defaults.am_m2 == 300.0 and defaults.h_tr_ms_w_k == 2730.0},
        {"check": "monthly_heating_path", "pass": heating_path["gamma_h"] == 0.5 and heating_path["tau_h"] == 10.0 and 0.0 < heating_path["eta_h_gn"] <= 1.0},
        {"check": "monthly_cooling_path", "pass": cooling_path["gamma_c"] == 2.0 and cooling_path["tau_c"] == 10.0 and 0.0 < cooling_path["eta_c_ls"] <= 1.0},
    ]
    return {
        "implemented_clause_12_equation_ids": sorted(IMPLEMENTED_CLAUSE_12_EQUATION_IDS),
        "implemented_clause_12_equation_count": len(IMPLEMENTED_CLAUSE_12_EQUATION_IDS),
        "implemented_clause_12_table_ids": sorted(IMPLEMENTED_CLAUSE_12_TABLE_IDS),
        "implemented_clause_12_table_count": len(IMPLEMENTED_CLAUSE_12_TABLE_IDS),
        "checks": checks,
        "all_checks_pass": all(c["pass"] for c in checks),
        "sample_values": {
            "gamma_h": gamma_h, "a_h": a_h, "eta_h_gn": eta_h,
            "gamma_c": gamma_c, "a_c": a_c, "eta_c_ls": eta_c,
            "tau_h": tau,
            "table12_heavy_5r1c": defaults.__dict__,
            "monthly_heating_path": heating_path,
            "monthly_cooling_path": cooling_path,
        },
    }


def run_annex_c_self_checks():
    """Run deterministic self-checks for Annex C implementation.

    These are equation-consistency tests, not Annex J simple-hourly reproduction.
    Annex J's hourly climate data are in EN 15265 and are not included in ISO 13790.
    """
    cm = eq_66_internal_heat_capacity_j_k([110000.0], [50.0])
    am = eq_65_effective_mass_area_m2(cm, [110000.0], [50.0])
    net = AnnexCNetwork.from_basic_inputs(
        area_floor_m2=20.0,
        area_total_internal_m2=90.0,
        area_mass_m2=am,
        heat_capacity_m_j_k=cm,
        h_tr_w_w_k=10.0,
        h_tr_op_w_k=30.0,
        h_ve_w_k=20.0,
    )
    base_hour = AnnexCHourInput(
        theta_e_deg_c=0.0,
        theta_sup_deg_c=0.0,
        phi_int_w=100.0,
        phi_sol_w=0.0,
        theta_air_h_set_deg_c=20.0,
        theta_air_c_set_deg_c=26.0,
        phi_h_max_w=5000.0,
        phi_c_max_w=-5000.0,
    )
    heating = calculate_actual_load_one_hour(network=net, hour=base_hour, theta_m_t_prev_deg_c=20.0)
    cooling = calculate_actual_load_one_hour(network=net, hour=base_hour, theta_m_t_prev_deg_c=30.0)
    limited_hour = AnnexCHourInput(
        theta_e_deg_c=0.0,
        theta_sup_deg_c=0.0,
        phi_int_w=100.0,
        phi_sol_w=0.0,
        theta_air_h_set_deg_c=20.0,
        theta_air_c_set_deg_c=26.0,
        phi_h_max_w=100.0,
        phi_c_max_w=-5000.0,
    )
    limited = calculate_actual_load_one_hour(network=net, hour=limited_hour, theta_m_t_prev_deg_c=20.0)
    checks = [
        {
            "check": "unrestricted_heating_reaches_air_setpoint",
            "pass": heating.mode == "heating" and (not heating.limited_by_available_power) and abs(heating.theta_air_ac_deg_c - 20.0) < 1e-9,
            "result": heating.__dict__,
        },
        {
            "check": "unrestricted_cooling_reaches_air_setpoint",
            "pass": cooling.mode == "cooling" and (not cooling.limited_by_available_power) and abs(cooling.theta_air_ac_deg_c - 26.0) < 1e-9,
            "result": cooling.__dict__,
        },
        {
            "check": "limited_heating_uses_available_power_and_misses_setpoint",
            "pass": limited.mode == "heating" and limited.limited_by_available_power and limited.phi_hc_nd_ac_w == 100.0 and limited.theta_air_ac_deg_c < 20.0,
            "result": limited.__dict__,
        },
    ]
    return {
        "implemented_annex_c_equation_ids": sorted(IMPLEMENTED_ANNEX_C_IDS),
        "implemented_annex_c_equation_count": len([x for x in IMPLEMENTED_ANNEX_C_IDS if x.startswith("EQ_C_")]),
        "implemented_clause_12_support_count": len([x for x in IMPLEMENTED_ANNEX_C_IDS if x in {"EQ_63", "EQ_64", "EQ_65", "EQ_66"}]),
        "checks": checks,
        "all_checks_pass": all(c["pass"] for c in checks),
    }


def write_report():
    out_dir = Path("reports")
    out_dir.mkdir(exist_ok=True)
    heating = validate_monthly_heating(tolerance_kwh=2.0)
    cooling = validate_monthly_cooling(tolerance_kwh=2.0)
    clause_6 = run_clause_6_self_checks()
    clause_7 = run_clause_7_self_checks()
    clause_8 = run_clause_8_self_checks()
    clause_9 = run_clause_9_self_checks()
    clause_10 = run_clause_10_self_checks()
    clause_11 = run_clause_11_self_checks()
    clause_12 = run_clause_12_self_checks()
    clause_13 = run_clause_13_self_checks()
    clause_14 = run_clause_14_self_checks()
    annex_b = run_annex_b_self_checks()
    annex_d = run_annex_d_self_checks()
    annex_e = run_annex_e_self_checks()
    annex_f = run_annex_f_self_checks()
    annex_g = run_annex_g_self_checks()
    annex_i = run_annex_i_self_checks()
    annex_a = run_annex_a_self_checks()
    clause_15 = run_clause_15_self_checks()
    annex_h = run_annex_h_self_checks()
    annex_k = run_annex_k_self_checks()
    en15265 = run_en15265_self_checks()
    annex_c = run_annex_c_self_checks()
    coverage = implementation_coverage()
    final_audit = write_final_audit_artifacts(out_dir)
    data = {
        "coverage": coverage,
        "clause_6_boundaries_zones": clause_6,
        "clause_7_energy_need_procedure": clause_7,
        "clause_8_transmission_heat_transfer": clause_8,
        "clause_9_ventilation_heat_transfer": clause_9,
        "clause_10_internal_heat_gains": clause_10,
        "clause_11_solar_heat_gains": clause_11,
        "clause_12_dynamic_parameters": clause_12,
        "clause_13_indoor_conditions": clause_13,
        "clause_14_energy_use_space_heating_cooling": clause_14,
        "clause_15_reporting": clause_15,
        "annex_a_parallel_reference_routes": annex_a,
        "annex_b_multizone_thermal_coupling": annex_b,
        "annex_d_alternative_monthly_cooling": annex_d,
        "annex_e_special_elements": annex_e,
        "annex_f_climate_related_data": annex_f,
        "annex_g_simplified_methods_standard_input_data": annex_g,
        "annex_i_utilization_factor_derivations": annex_i,
        "annex_h_accuracy_of_method": annex_h,
        "annex_k_flowcharts": annex_k,
        "en15265_integration_status": en15265,
        "final_whole_package_audit": final_audit,
        "annex_c_simple_hourly_5r1c": annex_c,
        "annex_j_monthly_heating": heating,
        "annex_j_monthly_cooling": cooling,
        "annex_j_simple_hourly_reference": TABLE_J3_SIMPLE_HOURLY_RESULTS_KWH,
    }
    (out_dir / "validation_report.json").write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")
    h_pass = sum(1 for r in heating if r["pass"])
    c_pass = sum(1 for r in cooling if r["pass"])
    clause_6_pass = sum(1 for r in clause_6["checks"] if r["pass"])
    clause_7_pass = sum(1 for r in clause_7["checks"] if r["pass"])
    clause_8_pass = sum(1 for r in clause_8["checks"] if r["pass"])
    clause_9_pass = sum(1 for r in clause_9["checks"] if r["pass"])
    clause_10_pass = sum(1 for r in clause_10["checks"] if r["pass"])
    clause_11_pass = sum(1 for r in clause_11["checks"] if r["pass"])
    clause_12_pass = sum(1 for r in clause_12["checks"] if r["pass"])
    clause_13_pass = sum(1 for r in clause_13["checks"] if r["pass"])
    clause_14_pass = sum(1 for r in clause_14["checks"] if r["pass"])
    annex_b_pass = sum(1 for r in annex_b["checks"] if r["pass"])
    annex_d_pass = sum(1 for r in annex_d["checks"] if r["pass"])
    annex_e_pass = sum(1 for r in annex_e["checks"] if r["pass"])
    annex_f_pass = sum(1 for r in annex_f["checks"] if r["pass"])
    annex_g_pass = sum(1 for r in annex_g["checks"] if r["pass"])
    annex_i_pass = sum(1 for r in annex_i["checks"] if r["pass"])
    annex_a_pass = sum(1 for r in annex_a["checks"] if r["pass"])
    clause_15_pass = sum(1 for r in clause_15["checks"] if r["pass"])
    annex_h_pass = sum(1 for r in annex_h["checks"] if r["pass"])
    annex_k_pass = sum(1 for r in annex_k["checks"] if r["pass"])
    en15265_pass = sum(1 for r in en15265["checks"] if r["pass"])
    annex_c_pass = sum(1 for r in annex_c["checks"] if r["pass"])

    md = []
    md.append("# ISO 13790:2008 validation report\n")
    md.append("## Implementation coverage\n")
    md.append(f"- Equation inventory rows: {coverage['total_equation_rows']}\n")
    md.append(f"- Implemented equation rows / helpers: {coverage['implemented_equation_rows']} direct inventory rows plus Annex J helper arithmetic\n")
    md.append(f"- Not implemented equation rows: {coverage['not_implemented_equation_rows']}\n")
    md.append("\nThis package is an audit-driven implementation scaffold. It now includes all audited non-header ISO 13790 equation/table inventory rows as implemented or explicitly classified no-code, plus the EN 15265 Case 6 hourly climate-data integration path for Annex J simple-hourly reproduction.\n")

    md.append("\n## Clause 6 boundaries, zones and area handling\n")
    md.append(f"- Clause 6 equations implemented: {clause_6['implemented_clause_6_equation_count']}/2 (1--2)\n")
    md.append(f"- Clause 6 tables implemented as Python data: {clause_6['implemented_clause_6_table_count']}/0\n")
    md.append(f"- Deterministic Clause 6 checks passing: {clause_6_pass}/{len(clause_6['checks'])}\n")
    md.append("\n| Check | Pass |\n|---|---:|\n")
    for r in clause_6["checks"]:
        md.append(f"| {r['check']} | {r['pass']} |\n")

    md.append("\n## Clause 7 building energy need procedure\n")
    md.append(f"- Clause 7 completion equations implemented: {clause_7['implemented_clause_7_equation_count']}/8 (4, 6, 10--15)\n")
    md.append(f"- Clause 7 tables implemented as Python data: {clause_7['implemented_clause_7_table_count']}/1 (Table 3)\n")
    md.append(f"- Deterministic Clause 7 checks passing: {clause_7_pass}/{len(clause_7['checks'])}\n")
    md.append("\n| Check | Pass |\n|---|---:|\n")
    for r in clause_7["checks"]:
        md.append(f"| {r['check']} | {r['pass']} |\n")

    md.append("\n## Clause 8 heat transfer by transmission\n")
    md.append(f"- Clause 8 equations implemented: {clause_8['implemented_clause_8_equation_count']}/4 (16--19)\n")
    md.append(f"- Clause 8 tables implemented as Python data: {clause_8['implemented_clause_8_table_count']}/1 (Table 4)\n")
    md.append(f"- Deterministic Clause 8 checks passing: {clause_8_pass}/{len(clause_8['checks'])}\n")
    md.append("\n| Check | Pass |\n|---|---:|\n")
    for r in clause_8["checks"]:
        md.append(f"| {r['check']} | {r['pass']} |\n")


    md.append("\n## Clause 9 heat transfer by ventilation\n")
    md.append(f"- Clause 9 equations implemented: {clause_9['implemented_clause_9_equation_count']}/14 (20--33)\n")
    md.append(f"- Clause 9 tables implemented as Python data: {clause_9['implemented_clause_9_table_count']}/1 (Table 5)\n")
    md.append(f"- Deterministic Clause 9 checks passing: {clause_9_pass}/{len(clause_9['checks'])}\n")
    md.append("\n| Check | Pass |\n|---|---:|\n")
    for r in clause_9["checks"]:
        md.append(f"| {r['check']} | {r['pass']} |\n")

    md.append("\n## Clause 10 internal heat gains\n")
    md.append(f"- Clause 10 equations implemented: {clause_10['implemented_clause_10_equation_count']}/6 (34--39)\n")
    md.append(f"- Clause 10 tables implemented as Python data: {clause_10['implemented_clause_10_table_count']}/1 (Table 6)\n")
    md.append(f"- Deterministic Clause 10 checks passing: {clause_10_pass}/{len(clause_10['checks'])}\n")
    md.append("\n| Check | Pass |\n|---|---:|\n")
    for r in clause_10["checks"]:
        md.append(f"| {r['check']} | {r['pass']} |\n")

    md.append("\n## Clause 11 solar heat gains\n")
    md.append(f"- Clause 11 equations implemented: {clause_11['implemented_clause_11_equation_count']}/12 (40--51)\n")
    md.append(f"- Clause 11 tables implemented as Python data: {clause_11['implemented_clause_11_table_count']}/1 (Table 7)\n")
    md.append(f"- Deterministic Clause 11 checks passing: {clause_11_pass}/{len(clause_11['checks'])}\n")
    md.append("\n| Check | Pass |\n|---|---:|\n")
    for r in clause_11["checks"]:
        md.append(f"| {r['check']} | {r['pass']} |\n")

    md.append("\n## Clause 12 dynamic parameters\n")
    md.append(f"- Clause 12 equations implemented: {clause_12['implemented_clause_12_equation_count']}/15 (52--66)\n")
    md.append(f"- Clause 12 tables implemented as Python data: {clause_12['implemented_clause_12_table_count']}/5 (Tables 8--12)\n")
    md.append(f"- Deterministic Clause 12 checks passing: {clause_12_pass}/{len(clause_12['checks'])}\n")
    md.append("\n| Check | Pass |\n|---|---:|\n")
    for r in clause_12["checks"]:
        md.append(f"| {r['check']} | {r['pass']} |\n")

    md.append("\n## Clause 13 indoor conditions\n")
    md.append(f"- Clause 13 equations implemented: {clause_13['implemented_clause_13_equation_count']}/6 (67--72)\n")
    md.append(f"- Clause 13 tables implemented as Python data: {clause_13['implemented_clause_13_table_count']}/1 (Table 13)\n")
    md.append(f"- Deterministic Clause 13 checks passing: {clause_13_pass}/{len(clause_13['checks'])}\n")
    md.append("\n| Check | Pass |\n|---|---:|\n")
    for r in clause_13["checks"]:
        md.append(f"| {r['check']} | {r['pass']} |\n")

    md.append("\n## Clause 14 energy use for space heating and cooling\n")
    md.append(f"- Clause 14 equations implemented: {clause_14['implemented_clause_14_equation_count']}/6 (73--78)\n")
    md.append(f"- Clause 14 tables implemented as Python data: {clause_14['implemented_clause_14_table_count']}/1 (Table 14)\n")
    md.append(f"- Deterministic Clause 14 checks passing: {clause_14_pass}/{len(clause_14['checks'])}\n")
    md.append("\n| Check | Pass |\n|---|---:|\n")
    for r in clause_14["checks"]:
        md.append(f"| {r['check']} | {r['pass']} |\n")

    md.append("\n## Clause 15 report\n")
    md.append(f"- Clause 15 equations implemented: {clause_15['implemented_clause_15_equation_count']}/0 (Clause 15 has no numbered equations)\n")
    md.append(f"- Clause 15 tables implemented as Python data: {clause_15['implemented_clause_15_table_count']}/0\n")
    md.append(f"- Deterministic Clause 15 checks passing: {clause_15_pass}/{len(clause_15['checks'])}\n")
    md.append("\n| Check | Pass |\n|---|---:|\n")
    for r in clause_15["checks"]:
        md.append(f"| {r['check']} | {r['pass']} |\n")

    md.append("\n## Annex A parallel routes in normative references\n")
    md.append(f"- Annex A equations implemented: {annex_a['implemented_annex_a_equation_count']}/0 (Annex A has no numbered equations)\n")
    md.append(f"- Annex A tables implemented as Python data: {annex_a['implemented_annex_a_table_count']}/1 (Table A.1)\n")
    md.append(f"- Deterministic Annex A checks passing: {annex_a_pass}/{len(annex_a['checks'])}\n")
    md.append("\n| Check | Pass |\n|---|---:|\n")
    for r in annex_a["checks"]:
        md.append(f"| {r['check']} | {r['pass']} |\n")

    md.append("\n## Annex B multi-zone calculation with thermal coupling\n")
    md.append(f"- Annex B equations implemented: {annex_b['implemented_annex_b_equation_count']}/4 (B.1--B.4)\n")
    md.append(f"- Annex B tables implemented as Python data: {annex_b['implemented_annex_b_table_count']}/0\n")
    md.append(f"- Deterministic Annex B checks passing: {annex_b_pass}/{len(annex_b['checks'])}\n")
    md.append("\n| Check | Pass |\n|---|---:|\n")
    for r in annex_b["checks"]:
        md.append(f"| {r['check']} | {r['pass']} |\n")

    md.append("\n## Annex D alternative monthly cooling formulation\n")
    md.append(f"- Annex D equations implemented: {annex_d['implemented_annex_d_equation_count']}/2 (D.1--D.2)\n")
    md.append(f"- Annex D tables implemented as Python data: {annex_d['implemented_annex_d_table_count']}/0\n")
    md.append(f"- Deterministic Annex D checks passing: {annex_d_pass}/{len(annex_d['checks'])}\n")
    md.append("\n| Check | Pass |\n|---|---:|\n")
    for r in annex_d["checks"]:
        md.append(f"| {r['check']} | {r['pass']} |\n")

    md.append("\n## Annex E heat transfer and solar heat gains of special elements\n")
    md.append(f"- Annex E equations implemented: {annex_e['implemented_annex_e_equation_count']}/21 (E.1--E.21)\n")
    md.append(f"- Annex E tables implemented as Python data: {annex_e['implemented_annex_e_table_count']}/2 (Tables E.1--E.2)\n")
    md.append(f"- Deterministic Annex E checks passing: {annex_e_pass}/{len(annex_e['checks'])}\n")
    md.append("\n| Check | Pass |\n|---|---:|\n")
    for r in annex_e["checks"]:
        md.append(f"| {r['check']} | {r['pass']} |\n")

    md.append("\n## Annex F climate-related data\n")
    md.append(f"- Annex F equations implemented: {annex_f['implemented_annex_f_equation_count']}/0 (Annex F has no numbered equations)\n")
    md.append(f"- Annex F tables implemented as Python data: {annex_f['implemented_annex_f_table_count']}/1 (Table F.1)\n")
    md.append(f"- Deterministic Annex F checks passing: {annex_f_pass}/{len(annex_f['checks'])}\n")
    md.append("\n| Check | Pass |\n|---|---:|\n")
    for r in annex_f["checks"]:
        md.append(f"| {r['check']} | {r['pass']} |\n")


    md.append("\n## Annex G simplified methods and standard input data\n")
    md.append(f"- Annex G equations implemented: {annex_g['implemented_annex_g_equation_count']}/7 (G.1--G.7)\n")
    md.append(f"- Annex G tables implemented as Python data: {annex_g['implemented_annex_g_table_count']}/12 (Tables G.1--G.12)\n")
    md.append(f"- Deterministic Annex G checks passing: {annex_g_pass}/{len(annex_g['checks'])}\n")
    md.append("\n| Check | Pass |\n|---|---:|\n")
    for r in annex_g["checks"]:
        md.append(f"| {r['check']} | {r['pass']} |\n")


    md.append("\n## Annex I utilization-factor derivations\n")
    md.append(f"- Annex I equations implemented: {annex_i['implemented_annex_i_equation_count']}/28 (I.1--I.28)\n")
    md.append(f"- Annex I tables implemented as Python data: {annex_i['implemented_annex_i_table_count']}/0\n")
    md.append(f"- Deterministic Annex I checks passing: {annex_i_pass}/{len(annex_i['checks'])}\n")
    md.append("\n| Check | Pass |\n|---|---:|\n")
    for r in annex_i["checks"]:
        md.append(f"| {r['check']} | {r['pass']} |\n")

    md.append("\n## Annex H accuracy of the method\n")
    md.append(f"- Annex H equations implemented: {annex_h['implemented_annex_h_equation_count']}/0 (Annex H has no numbered equations)\n")
    md.append(f"- Annex H tables implemented as Python data: {annex_h['implemented_annex_h_table_count']}/1 (Table H.1)\n")
    md.append(f"- Deterministic Annex H checks passing: {annex_h_pass}/{len(annex_h['checks'])}\n")
    md.append("\n| Check | Pass |\n|---|---:|\n")
    for r in annex_h["checks"]:
        md.append(f"| {r['check']} | {r['pass']} |\n")

    md.append("\n## Annex K flow charts of the calculation procedures\n")
    md.append(f"- Annex K equations implemented: {annex_k['implemented_annex_k_equation_count']}/0 (Annex K has no numbered equations)\n")
    md.append(f"- Annex K tables implemented as Python data: {annex_k['implemented_annex_k_table_count']}/0\n")
    md.append(f"- Deterministic Annex K checks passing: {annex_k_pass}/{len(annex_k['checks'])}\n")
    md.append("\n| Check | Pass |\n|---|---:|\n")
    for r in annex_k["checks"]:
        md.append(f"| {r['check']} | {r['pass']} |\n")

    md.append("\n## Annex C simple-hourly 5R1C implementation\n")
    md.append(f"- Annex C equations implemented: {annex_c['implemented_annex_c_equation_count']}/13 (C.1--C.13)\n")
    md.append(f"- Clause 12 support equations implemented: {annex_c['implemented_clause_12_support_count']}/4 (63--66)\n")
    md.append(f"- Deterministic self-checks passing: {annex_c_pass}/{len(annex_c['checks'])}\n")
    md.append("\n| Check | Pass |\n|---|---:|\n")
    for r in annex_c["checks"]:
        md.append(f"| {r['check']} | {r['pass']} |\n")

    md.append("\n## Annex J monthly method validation\n")
    md.append("Annex J monthly tables are checked with a 2 kWh tolerance because the printed intermediate values are rounded.\n")
    md.append(f"- Heating rows passing: {h_pass}/{len(heating)}\n")
    md.append(f"- Cooling rows passing: {c_pass}/{len(cooling)}\n")
    md.append("\n### Heating monthly method\n")
    md.append("| Month | Standard QH,nd kWh | Calculated kWh | Error kWh | Pass |\n|---|---:|---:|---:|---:|\n")
    for r in heating:
        md.append(f"| {r['month']} | {r['QH_nd']} | {r['calculated_QH_nd']:.3f} | {r['error_kwh']:.3f} | {r['pass']} |\n")
    md.append("\n### Cooling monthly method\n")
    md.append("| Month | Standard QC,nd kWh | Calculated kWh | Error kWh | Pass |\n|---|---:|---:|---:|---:|\n")
    for r in cooling:
        md.append(f"| {r['month']} | {r['QC_nd']} | {r['calculated_QC_nd']:.3f} | {r['error_kwh']:.3f} | {r['pass']} |\n")
    md.append("\n## EN 15265 / Annex J simple hourly method\n")
    md.append(f"- EN 15265 integration checks passing: {en15265_pass}/{len(en15265['checks'])}\n")
    status = en15265.get("integration_status", {})
    md.append(f"- Climate data file present: {status.get('data_file_present')}\n")
    md.append(f"- Records: {status.get('records', 'n/a')}\n")
    climate_check = status.get("annex_j_table_j2_climate_check", {})
    md.append(f"- Monthly climate aggregation against ISO 13790 Table J.2: {climate_check.get('all_pass', False)}\n")
    j3_attempt = status.get("annex_j_table_j3_simple_hourly_attempt", {})
    md.append(f"- Annex C 5R1C run against Table J.3 with tolerance {j3_attempt.get('tolerance_kwh', 'n/a')} kWh: {j3_attempt.get('all_pass', False)}\n")
    if j3_attempt:
        calc_year = j3_attempt.get("calculated_yearly", {})
        ref_year = j3_attempt.get("reference_yearly", {})
        md.append("\n### Table J.3 yearly comparison\n")
        md.append("| Quantity | Calculated kWh | Reference kWh | Error kWh |\n|---|---:|---:|---:|\n")
        for key, label in [("heating_kwh", "Heating"), ("cooling_kwh", "Cooling"), ("internal_gains_kwh", "Internal gains")]:
            calc = calc_year.get(key)
            ref = ref_year.get(key)
            if calc is not None and ref is not None:
                md.append(f"| {label} | {calc:.3f} | {ref:.3f} | {calc-ref:.3f} |\n")
        md.append("\n### Table J.3 monthly comparison\n")
        for quantity in ["heating", "cooling", "internal_gains"]:
            md.append(f"\n#### {quantity}\n")
            md.append("| Month | Calculated kWh | Reference kWh | Error kWh | Pass |\n|---:|---:|---:|---:|---:|\n")
            for r in j3_attempt.get("comparisons", {}).get(quantity, []):
                md.append(f"| {r['month']} | {r['calculated_kwh']:.3f} | {r['reference_kwh']:.3f} | {r['error_kwh']:.3f} | {r['pass']} |\n")
    (out_dir / "validation_report.md").write_text("".join(md), encoding="utf-8")
    print("ISO 13790:2008 validation report generated")
    print(f"Clause 6 self-checks: {clause_6_pass}/{len(clause_6['checks'])} pass")
    print(f"Clause 7 self-checks: {clause_7_pass}/{len(clause_7['checks'])} pass")
    print(f"Clause 8 self-checks: {clause_8_pass}/{len(clause_8['checks'])} pass")
    print(f"Clause 9 self-checks: {clause_9_pass}/{len(clause_9['checks'])} pass")
    print(f"Clause 10 self-checks: {clause_10_pass}/{len(clause_10['checks'])} pass")
    print(f"Clause 11 self-checks: {clause_11_pass}/{len(clause_11['checks'])} pass")
    print(f"Clause 12 self-checks: {clause_12_pass}/{len(clause_12['checks'])} pass")
    print(f"Clause 13 self-checks: {clause_13_pass}/{len(clause_13['checks'])} pass")
    print(f"Clause 14 self-checks: {clause_14_pass}/{len(clause_14['checks'])} pass")
    print(f"Clause 15 self-checks: {clause_15_pass}/{len(clause_15['checks'])} pass")
    print(f"Annex A self-checks: {annex_a_pass}/{len(annex_a['checks'])} pass")
    print(f"Annex B self-checks: {annex_b_pass}/{len(annex_b['checks'])} pass")
    print(f"Annex D self-checks: {annex_d_pass}/{len(annex_d['checks'])} pass")
    print(f"Annex E self-checks: {annex_e_pass}/{len(annex_e['checks'])} pass")
    print(f"Annex F self-checks: {annex_f_pass}/{len(annex_f['checks'])} pass")
    print(f"Annex G self-checks: {annex_g_pass}/{len(annex_g['checks'])} pass")
    print(f"Annex I self-checks: {annex_i_pass}/{len(annex_i['checks'])} pass")
    print(f"Annex H self-checks: {annex_h_pass}/{len(annex_h['checks'])} pass")
    print(f"Annex K self-checks: {annex_k_pass}/{len(annex_k['checks'])} pass")
    print(f"EN 15265 integration self-checks: {en15265_pass}/{len(en15265['checks'])} pass")
    print(f"Final whole-package audit: {final_audit['implemented_or_no_code_rows']}/{final_audit['total_rows']} rows implemented or explicitly no-code; unresolved={final_audit['unresolved_rows']}")
    print(f"Annex C self-checks: {annex_c_pass}/{len(annex_c['checks'])} pass")
    print(f"Monthly heating: {h_pass}/{len(heating)} rows pass with 2 kWh tolerance")
    print(f"Monthly cooling: {c_pass}/{len(cooling)} rows pass with 2 kWh tolerance")
    print(f"Implemented inventory equation rows: {coverage['implemented_equation_rows']}/{coverage['total_equation_rows']}")
    print("Reports: reports/validation_report.md, reports/validation_report.json, reports/final_audit_report.md")


if __name__ == "__main__":
    write_report()
