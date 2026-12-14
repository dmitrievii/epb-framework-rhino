from __future__ import annotations
import json, sys
from pathlib import Path
from standard_core.schema_validation import (_validate_minimal_case, _validate_core_equation_case, _validate_table_lookup_case, _validate_annex_equation_case, _validate_v05_source_blocker_case, _validate_method3_iteration_quality_control_case, _validate_compliance_cross_clause_case, _validate_companion_tr_validation_case)
from standard_core.photovoltaic import pv_monthly_plane_irradiation_kwh_m2, pv_monthly_electricity_kwh
from standard_core.tables import get_main_method_table
from standard_core.application_data import get_annex_a_application_table
from standard_core.informative_defaults import get_annex_b_informative_table, get_annex_c_informative_table
from standard_core.solar_thermal_method2 import solar_storage_heat_loss_kwh
from standard_core.solar_thermal_method3 import iterated_average_collector_temperature_c, method3_auxiliary_energy_kwh, run_method3_four_pass_iteration
from standard_core.annex_f import get_annex_f_informative_table, annex_f_rated_pump_power_w, annex_f_auxiliary_electricity_kwh_year, annex_f_external_heat_pump_water_heating_efficiency
from standard_core.quality_control import build_clause7_quality_control_report
from standard_core.compliance_check import build_clause8_compliance_check
from standard_core.cross_clause_audit import run_cross_clause_traceability_audit
from standard_core.companion_tr_validation import run_companion_tr_validation

def main() -> int:
    if len(sys.argv)!=2:
        print("Usage: python run_case.py <example.json>",file=sys.stderr); return 2
    path=Path(sys.argv[1]); data=json.loads(path.read_text(encoding='utf-8')); model=data.get('model')
    validator=_validate_minimal_case if model=='audit_only' else _validate_core_equation_case if model=='pv_monthly_smoke' else _validate_table_lookup_case if model=='table_lookup' else _validate_annex_equation_case if model=='annex_f_auxiliary_smoke' else _validate_v05_source_blocker_case if model=='v05_source_blocker_smoke' else _validate_method3_iteration_quality_control_case if model=='method3_iteration_quality_control' else _validate_compliance_cross_clause_case if model=='compliance_cross_clause' else _validate_companion_tr_validation_case if model=='companion_tr_validation_replay' else None
    if validator is None:
        print(f"Unsupported model: {model}",file=sys.stderr); return 2
    errors=validator(data)
    if errors:
        print("Schema validation failed:",file=sys.stderr)
        for e in errors: print(f"- {e}",file=sys.stderr)
        return 2
    outputs=Path('outputs'); reports=Path('reports'); outputs.mkdir(exist_ok=True); reports.mkdir(exist_ok=True)
    if model=='audit_only':
        payload={'case_id':data['case_id'],'standard':data['standard'],'package_version':data['package_version'],'status':'audit_only_v0.8','numerical_outputs':{},'comments':'Inventory/audit smoke case; no physical calculation requested.'}
    elif model=='annex_f_auxiliary_smoke':
        i=data['inputs']; rated=annex_f_rated_pump_power_w(i['motor_power_w'],i['control_mode_code']); annual=annex_f_auxiliary_electricity_kwh_year(rated,i['controller_power_w'])
        payload={'case_id':data['case_id'],'standard':data['standard'],'package_version':data['package_version'],'status':'annex_f_smoke_case_pass','numerical_outputs':{'rated_pump_power_w':rated,'annual_auxiliary_electricity_kwh':annual},'comments':'Runnable Annex F.3 procedure/Formula (F.1) smoke case; not a source validation benchmark.'}
    elif model=='v05_source_blocker_smoke':
        i=data['inputs']; q38=solar_storage_heat_loss_kwh(**i['formula_38']); theta58=iterated_average_collector_temperature_c(**i['formula_58']); aux=method3_auxiliary_energy_kwh(**i['auxiliary_branch']); eta_hp=annex_f_external_heat_pump_water_heating_efficiency(**i['annex_f_heat_pump_f5'])
        payload={'case_id':data['case_id'],'standard':data['standard'],'package_version':data['package_version'],'status':'v05_source_blocker_smoke_pass','numerical_outputs':{'formula_38_storage_heat_loss_kwh':q38,'formula_58_average_collector_temperature_c':theta58,'method3_auxiliary_energy_kwh':aux,'annex_f_external_heat_pump_efficiency':eta_hp},'comments':'Runnable v0.5 source-blocker closure smoke case; software verification only, not a source validation benchmark.'}
    elif model=='method3_iteration_quality_control':
        i=data['inputs']; responses=i['storage_responses']
        def storage_module(**kwargs):
            return responses[kwargs['iteration_number']]
        iteration=run_method3_four_pass_iteration(storage_module=storage_module, **i['method3'])
        q=i['quality_control']; qc=build_clause7_quality_control_report(3,q['input_data'],q['output_data'],q['evidence'])
        payload={'case_id':data['case_id'],'standard':data['standard'],'package_version':data['package_version'],'status':'method3_iteration_smoke_pass','numerical_outputs':{'final_loop_output_kwh':iteration['final_outputs']['Qsol;loop;out'],'final_storage_request_kwh':iteration['final_outputs']['Qsol;loop;out;req'],'final_auxiliary_energy_kwh':iteration['final_outputs']['Esol;aux'],'iteration_count':len(iteration['iterations'])},'method3':iteration,'quality_control':qc,'comments':'Runnable four-pass Method 3/storage-interface smoke case. This case intentionally supplies no companion-TR evidence, so its local Clause 7 evidence status remains external_reference_required; v0.8 provides the companion-TR replay separately.'}
    elif model=='compliance_cross_clause':
        i=data['inputs']; compliance=build_clause8_compliance_check(i['method_number'], i['evidence']); cross_clause=run_cross_clause_traceability_audit('.')
        payload={'case_id':data['case_id'],'standard':data['standard'],'package_version':data['package_version'],'status':'compliance_cross_clause_smoke_pass' if cross_clause['package_local_pass'] else 'cross_clause_audit_failed','numerical_outputs':{'method_number':i['method_number'],'cross_clause_methods_passed':sum(1 for x in cross_clause['methods'].values() if x['package_local_pass'])},'compliance_check':compliance,'cross_clause_audit':cross_clause,'comments':'Runnable Clause 8 evidence/check and package-local cross-clause traceability smoke case. It does not constitute certification or a legal compliance determination.'}
    elif model=='companion_tr_validation_replay':
        validation=run_companion_tr_validation('.')
        m2=next(c for c in validation['cases'] if c['method_number']==2)
        m3=next(c for c in validation['cases'] if c['method_number']==3)
        qc2=build_clause7_quality_control_report(2, {'validation_reference':'CEN/TR 15316-6-6 Table 7/8'}, {'replay_status':m2['software_replay_status']}, {'technical_report_validation':{'reference':m2['reference'],'pass_fail':m2['pass_fail']}})
        qc3=build_clause7_quality_control_report(3, {'validation_reference':'CEN/TR 15316-6-6 Table 9'}, {'replay_status':m3['software_replay_status']}, {'technical_report_validation':{'reference':m3['reference'],'pass_fail':m3['pass_fail']}})
        payload={'case_id':data['case_id'],'standard':data['standard'],'package_version':data['package_version'],'status':'companion_tr_validation_reference_replayed_with_source_conflicts','numerical_outputs':{'validation_cases':len(validation['cases']),'cross_document_conflicts':len(validation['cross_document_conflicts']),'method2_qc_status':qc2['status'],'method3_qc_status':qc3['status']},'validation':validation,'quality_control':{'method2':qc2,'method3':qc3},'comments':'Companion TR worked examples are replayed as informative validation references. No normative pass/fail is claimed because CEN/TR 15316-6-6 Clause 12 provides no validation results/tolerance and source conflicts remain.'}
    elif model=='table_lookup':
        i=data['inputs']; section=i['section']; n=i['table_number']; getter={'main':get_main_method_table,'A':get_annex_a_application_table,'B':get_annex_b_informative_table,'C':get_annex_c_informative_table,'F':get_annex_f_informative_table}[section]
        table=getter(n)
        payload={'case_id':data['case_id'],'standard':data['standard'],'package_version':data['package_version'],'status':'table_lookup_pass','numerical_outputs':{},'table':table,'comments':'Traceable table lookup; informative Annex B/C/F data are opt-in and not silently applied.'}
    else:
        i=data['inputs']; plane=pv_monthly_plane_irradiation_kwh_m2(i['horizontal_monthly_irradiation_kwh_m2'],i['monthly_tilt_orientation_factor'])
        electricity=pv_monthly_electricity_kwh(plane,i['peak_power_kw'],i['system_performance_factor'],i['reference_irradiance_kw_m2'])
        payload={'case_id':data['case_id'],'standard':data['standard'],'package_version':data['package_version'],'status':'engineering_smoke_case_pass','numerical_outputs':{'pv_plane_monthly_irradiation_kwh_m2':plane,'pv_monthly_electricity_kwh':electricity},'comments':'Runnable smoke calculation for Formulas (66) and (65). It is not a source validation benchmark.'}
    (outputs/f"{data['case_id']}_result.json").write_text(json.dumps(payload,indent=2)+'\n',encoding='utf-8')
    (reports/f"{data['case_id']}_report.md").write_text(f"# Case report — {data['case_id']}\n\nStatus: **{payload['status']}**\n\n```json\n{json.dumps(payload['numerical_outputs'],indent=2)}\n```\n\nThis is a runnable package case. Companion-TR replay cases are informative validation-reference checks and do not create a normative acceptance tolerance.\n",encoding='utf-8')
    print(json.dumps(payload,indent=2)); return 0

if __name__=='__main__': raise SystemExit(main())
