from __future__ import annotations
import csv, json
from pathlib import Path
import pytest
from standard_core.solar_thermal_method3 import run_method3_four_pass_iteration, validate_method3_alternative_iteration_count
from standard_core.quality_control import build_clause7_quality_control_report, check_orientation_symmetry, sum_hourly_energy_kwh
ROOT=Path(__file__).resolve().parents[1]

BASE=dict(
    loop_location="HS", heated_room_temperature_c=20.0, outside_air_temperature_c=10.0,
    solar_irradiance_w_m2=600.0, collector_module_area_m2=2.0, collector_module_count=2,
    peak_collector_efficiency=0.75, incidence_angle_modifier=0.95, first_order_loss_w_m2k=3.5,
    second_order_loss_w_m2k2=0.015, collector_mass_flow_kg_s=0.05, water_specific_heat_j_kgk=4186.0,
    collector_pump_power_w=40.0, controller_power_w=5.0, loop_heat_loss_coefficient_w_k=8.0,
    calculation_interval_h=1.0, previous_loop_inlet_temperature_c=30.0,
    previous_storage_accepted_heat_kwh=0.85, space_heating_demand_kwh=1.0,
)

def _responses():
    return [
        {"storage_bottom_temperature_c":38.0,"collector_loop_inlet_temperature_c":32.0,"accepted_storage_heat_kwh":1.10},
        {"storage_bottom_temperature_c":39.0,"collector_loop_inlet_temperature_c":33.0,"accepted_storage_heat_kwh":1.00},
        {"storage_bottom_temperature_c":40.0,"collector_loop_inlet_temperature_c":34.0,"accepted_storage_heat_kwh":0.90},
        {"storage_bottom_temperature_c":41.0,"collector_loop_inlet_temperature_c":35.0,"accepted_storage_heat_kwh":0.80},
    ]

def test_method3_four_pass_normal_final_call_and_request_cap():
    calls=[]; responses=_responses()
    def storage_module(**kwargs):
        calls.append(kwargs.copy()); return responses[kwargs['iteration_number']]
    result=run_method3_four_pass_iteration(storage_module=storage_module,**BASE)
    assert [r['Nsol;it'] for r in result['iterations']]==[0,1,2,3]
    assert [r['SOL_FINAL'] for r in result['iterations']]==[False,False,False,True]
    assert [c['iteration_number'] for c in calls]==[0,1,2,3]
    assert [c['sol_final'] for c in calls]==[False,False,False,True]
    assert result['iterations'][-1]['final_request_capped'] is True
    assert result['final_outputs']['Qsol;loop;out;req']==pytest.approx(BASE['previous_storage_accepted_heat_kwh'])
    assert result['final_outputs']['Nsol;it']==3 and result['final_outputs']['SOL_FINAL'] is True
    assert result['final_outputs']['Esol;aux']==pytest.approx(0.005)


def test_method3_threshold_zeros_all_heat_outputs_and_overrides_return_temperature():
    params=BASE|{"solar_irradiance_w_m2":1.0,"previous_storage_accepted_heat_kwh":0.0}
    returned=[]
    def storage_module(**kwargs):
        returned.append(kwargs)
        return {"storage_bottom_temperature_c":25.0,"collector_loop_inlet_temperature_c":99.0,"accepted_storage_heat_kwh":0.0}
    result=run_method3_four_pass_iteration(storage_module=storage_module,**params)
    for row in result['iterations']:
        assert row['threshold_applied'] is True
        assert row['Qsol;gen']==row['Qsol;col;out']==row['Qsol;loop;out']==row['Qsol;loop;ls']==0.0
        assert row['collector_loop_inlet_temperature_c']==25.0
        assert row['zero_output_return_override'] is True
    assert all(call['storage_heat_input_request_kwh']==0 for call in returned)
    assert result['final_outputs']['Esol;aux']==pytest.approx((5+40)/1000)
    assert result['final_outputs']['Qsol;loop;ls;rbl']==0.0


def test_method3_storage_action_is_retained_without_forcing_acceptance_equal_to_loop_output():
    responses=_responses(); responses[-1]['accepted_storage_heat_kwh']=0.2
    def storage_module(**kwargs): return responses[kwargs['iteration_number']]
    result=run_method3_four_pass_iteration(storage_module=storage_module,**BASE)
    assert result['final_outputs']['Qsto;sol;in']==pytest.approx(0.2)
    assert result['final_outputs']['Qsol;loop;out'] > result['final_outputs']['Qsto;sol;in']


def test_method3_rejects_non_hourly_and_bad_storage_contract():
    with pytest.raises(ValueError,match='1 h'):
        run_method3_four_pass_iteration(storage_module=lambda **k:{},**(BASE|{"calculation_interval_h":0.5}))
    with pytest.raises(ValueError,match='missing'):
        run_method3_four_pass_iteration(storage_module=lambda **k:{"storage_bottom_temperature_c":20},**BASE)


def test_annex_a_alternative_iteration_count_boundary_without_invented_criterion():
    assert validate_method3_alternative_iteration_count(2)==2
    assert validate_method3_alternative_iteration_count(4)==4
    with pytest.raises(ValueError): validate_method3_alternative_iteration_count(1)
    with pytest.raises(ValueError): validate_method3_alternative_iteration_count(2.5)


def test_orientation_symmetry_sum_first_and_exact_no_invented_tolerance():
    ok=check_orientation_symmetry([1.0,2.0],[1.0,2.0]); assert ok['pass'] is True and ok['individual_values_checked'] is True
    sum_fail=check_orientation_symmetry([1.0,2.0],[1.0,2.1]); assert sum_fail['pass'] is False and sum_fail['individual_values_checked'] is False and sum_fail['values_same'] is None
    exact_fail=check_orientation_symmetry([1.0,2.0],[1.5,1.5]); assert exact_fail['sum_same'] is True and exact_fail['values_same'] is False


def test_hourly_energy_sum_normal_zero_and_sign():
    assert sum_hourly_energy_kwh([1.0,0.0,2.0])==3.0
    assert sum_hourly_energy_kwh([0.0])==0.0
    assert sum_hourly_energy_kwh([1.0,-0.25])==0.75
    with pytest.raises(ValueError): sum_hourly_energy_kwh([])


def test_clause7_method1_requires_source_test_report_reference():
    missing=build_clause7_quality_control_report(1,{"in":1},{"out":2},{})
    assert missing['status']=='external_reference_required'
    complete=build_clause7_quality_control_report(1,{"in":1},{"out":2},{"test_report_standard":"EN 12976-2","test_report_reference":"report-123"})
    assert complete['status']=='complete'


def test_clause7_method2_and_method3_support_external_adjudicated_evidence():
    for method in (2,3):
        missing=build_clause7_quality_control_report(method,{"in":1},{"out":2},{})
        assert missing['status']=='external_reference_required'
        recorded=build_clause7_quality_control_report(method,{"in":1},{"out":2},{"technical_report_validation":{"reference":"external TR case","pass_fail":"pass"}})
        assert recorded['status']=='complete'
        failed=build_clause7_quality_control_report(method,{"in":1},{"out":2},{"technical_report_validation":{"reference":"external TR case","pass_fail":"fail"}})
        assert failed['status']=='failed'


def test_clause7_method4_factor_table_evidence():
    evidence={"annual_ftlt_table":{"lat":1},"annual_fperf_table":{"lat":1},"building_location":"site"}
    assert build_clause7_quality_control_report(4,{"Esol;hor":1000},{"Eel;pv;out":100},evidence)['status']=='complete'


def test_clause7_method5_checks_factor_basis_and_optional_symmetry():
    evidence={"monthly_ftlt_table":{"m":[1]*12},"monthly_fperf_table":{"m":[0.8]*12},"building_location":"site","conversion_factors_consider_direct_incidence_angles":True,"conversion_factors_consider_isotropic_diffuse_radiation":True,"orientation_values":[1,2],"symmetric_orientation_values":[1,2]}
    report=build_clause7_quality_control_report(5,{"Esol;hor,m":[1]},{"Eel;pv;out,m":[1]},evidence)
    assert report['status']=='complete'
    bad=evidence|{"conversion_factors_consider_isotropic_diffuse_radiation":False}
    assert build_clause7_quality_control_report(5,{"in":1},{"out":1},bad)['status']=='failed'


def test_clause7_method6_annualizes_hourly_values_and_requires_symmetry():
    evidence={"hourly_electricity_output_kwh":[1,2,3],"hourly_climate_data":{"Esol;hor":[10,20,30],"Idin":[5,10,15]},"orientation_values":[1,2],"symmetric_orientation_values":[1,2]}
    report=build_clause7_quality_control_report(6,{"hourly":True},{"Eel;pv;out,h":[1,2,3]},evidence)
    assert report['status']=='complete'
    assert report['annualized_hourly_electricity_kwh']==6
    assert report['annualized_hourly_climate_value_sums']=={"Esol;hor":60,"Idin":30}


def test_v06_procedure_inventory_has_no_not_yet_implemented_rows_and_keeps_external_dependencies():
    with (ROOT/'audit_inventory/implementation_map.csv').open(encoding='utf-8',newline='') as f: rows=list(csv.DictReader(f))
    assert [r['audit_id'] for r in rows if r['status']=='not_yet_implemented']==[]
    by_id={r['audit_id']:r for r in rows}
    assert by_id['EN15316-4-3-PROC-M3-ITERATION']['status']=='implemented'
    assert by_id['EN15316-4-3-PROC-QUALITY-CONTROL']['status']=='implemented'
    assert by_id['EN15316-4-3-PROC-M3-ALT-FINALIZATION']['status']=='external_reference_required'
    assert by_id['EN15316-4-3-EXT-TR-VALIDATION']['status']=='implemented_as_validation_reference'
    assert by_id['EN15316-4-3-EXT-TR-SPREADSHEETS']['status']=='external_reference_required'


def test_v06_runnable_example_schema_contract():
    data=json.loads((ROOT/'examples/method3_iteration_quality_control_case.json').read_text(encoding='utf-8'))
    from standard_core.schema_validation import _validate_method3_iteration_quality_control_case
    assert _validate_method3_iteration_quality_control_case(data)==[]
