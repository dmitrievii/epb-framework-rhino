from __future__ import annotations
import csv, json
from pathlib import Path
import pytest
from standard_core import application_data as a
from standard_core import informative_defaults as b
from standard_core import annex_f as f
from standard_core.schema_validation import _validate_annex_equation_case
ROOT=Path(__file__).resolve().parents[1]

NORMAL = [
 (a.annex_a_solar_pump_power_w,(25,2,2,4),41),
 (a.annex_a_storage_heat_loss_coefficient_w_k,(45,'typical'),(16.66+8.33*(45**0.4))/45),
 (a.annex_a_storage_heat_exchanger_value_w_k,(100,2,4),800),
 (a.annex_a_collector_loop_pipe_heat_loss_coefficient_w_k,([2,3],[0.5,1]),4),
 (a.annex_a_default_collector_loop_pipe_heat_loss_coefficient_w_k,(5,.5,2,4),9),
 (a.annex_a_collector_loop_efficiency,(.8,3,10,100),.76),
 (a.annex_a_monthly_water_heating_heat_use_kwh,(31,2.1),39.06),
 (a.annex_a_controller_power_source_literal_w,(1,10),10),
 (a.annex_a_installed_collector_area_m2,(2,4),8),
 (a.annex_a_collector_loop_mass_flow_kg_s,(.02,10),.2),
 (b.annex_b_solar_pump_power_w,(25,2,2,4),41),
 (b.annex_b_storage_heat_loss_coefficient_w_k,(45,'typical'),(16.66+8.33*(45**0.4))/45),
 (b.annex_b_storage_heat_exchanger_value_w_k,(100,2,4),800),
 (b.annex_b_collector_loop_pipe_heat_loss_coefficient_w_k,([2,3],[.5,1]),4),
 (b.annex_b_default_collector_loop_pipe_heat_loss_coefficient_w_k,(5,.5,2,4),9),
 (b.annex_b_collector_loop_efficiency,(.8,3,10,100),.76),
 (b.annex_b_monthly_water_heating_heat_use_kwh,(31,2.1),39.06),
 (b.annex_b_controller_power_source_literal_w,(1,10),10),
 (b.annex_b_installed_collector_area_m2,(2,4),8),
 (b.annex_b_collector_loop_mass_flow_kg_s,(.02,10),.2),
 (f.annex_f_auxiliary_electricity_kwh_year,(40,2),97.52),
 (f.annex_f_external_boiler_water_heating_efficiency,(10,10,2.5,1,0),.76),
 (f.annex_f_external_boiler_fuel_kwh_day,(10,10,.1,80),15.375),
 (f.annex_f_external_boiler_electricity_kwh_day,(1,.2),1.2),
 (f.annex_f_external_boiler_on_time_h_day,(10,10,.1),1.23),
 (f.annex_f_integrated_fuel_water_heating_efficiency,(.7,10,2,.5,40),.7672),
 (f.annex_f_integrated_fuel_consumption_kwh_day,(10,.5),20),
 (f.annex_f_immersion_water_heating_efficiency,(),.4),
 (f.annex_f_immersion_electricity_kwh_day,(10,),10),
]

@pytest.mark.parametrize('func,args,expected', NORMAL)
def test_annex_equation_normal(func,args,expected):
    assert func(*args)==pytest.approx(expected)

BOUNDARY = [
 (a.annex_a_solar_pump_power_w,(0,0,0,0),0),
 (a.annex_a_storage_heat_loss_coefficient_w_k,(0,'typical'),16.66/45),
 (a.annex_a_storage_heat_exchanger_value_w_k,(0,2,4),0),
 (a.annex_a_collector_loop_pipe_heat_loss_coefficient_w_k,([],[]),0),
 (a.annex_a_default_collector_loop_pipe_heat_loss_coefficient_w_k,(0,0,2,4),0),
 (a.annex_a_collector_loop_efficiency,(0,3,10,100),1),
 (a.annex_a_monthly_water_heating_heat_use_kwh,(0,2.1),0),
 (a.annex_a_controller_power_source_literal_w,(0,10),0),
 (a.annex_a_installed_collector_area_m2,(2,0),0),
 (a.annex_a_collector_loop_mass_flow_kg_s,(0,10),0),
 (b.annex_b_solar_pump_power_w,(0,0,0,0),0),
 (b.annex_b_storage_heat_loss_coefficient_w_k,(0,'worst'),26/45),
 (b.annex_b_storage_heat_exchanger_value_w_k,(0,2,4),0),
 (b.annex_b_collector_loop_pipe_heat_loss_coefficient_w_k,([],[]),0),
 (b.annex_b_default_collector_loop_pipe_heat_loss_coefficient_w_k,(0,0,2,4),0),
 (b.annex_b_collector_loop_efficiency,(0,3,10,100),1),
 (b.annex_b_monthly_water_heating_heat_use_kwh,(0,2.1),0),
 (b.annex_b_controller_power_source_literal_w,(0,10),0),
 (b.annex_b_installed_collector_area_m2,(2,0),0),
 (b.annex_b_collector_loop_mass_flow_kg_s,(0,10),0),
 (f.annex_f_auxiliary_electricity_kwh_year,(0,0),0),
 (f.annex_f_external_boiler_water_heating_efficiency,(0,10,1,0,0),0),
 (f.annex_f_external_boiler_fuel_kwh_day,(0,10,0,80),0),
 (f.annex_f_external_boiler_electricity_kwh_day,(0,0),0),
 (f.annex_f_external_boiler_on_time_h_day,(0,10,0),0),
 (f.annex_f_integrated_fuel_water_heating_efficiency,(0,10,2,.5,40),0),
 (f.annex_f_integrated_fuel_consumption_kwh_day,(0,.5),0),
 (f.annex_f_immersion_water_heating_efficiency,(),.4),
 (f.annex_f_immersion_electricity_kwh_day,(0,),0),
]

@pytest.mark.parametrize('func,args,expected', BOUNDARY)
def test_annex_equation_boundary(func,args,expected):
    assert func(*args)==pytest.approx(expected)

# Scale identities make the declared products/ratios explicit. The empirical storage formula is verified separately because V^0.4 is nonlinear.
UNIT_CASES = [
 (a.annex_a_solar_pump_power_w,(0,2,2,4),(0,2,4,4),2),
 (a.annex_a_storage_heat_exchanger_value_w_k,(100,2,4),(100,4,4),2),
 (a.annex_a_collector_loop_pipe_heat_loss_coefficient_w_k,([2],[.5]),([4],[.5]),2),
 (a.annex_a_default_collector_loop_pipe_heat_loss_coefficient_w_k,(0,.5,2,4),(0,.5,4,4),2),
 (a.annex_a_collector_loop_efficiency,(.8,3,10,100),(.8,3,20,200),1),
 (a.annex_a_monthly_water_heating_heat_use_kwh,(31,2),(31,4),2),
 (a.annex_a_controller_power_source_literal_w,(1,10),(1,20),2),
 (a.annex_a_installed_collector_area_m2,(2,4),(4,4),2),
 (a.annex_a_collector_loop_mass_flow_kg_s,(.02,10),(.04,10),2),
 (b.annex_b_solar_pump_power_w,(0,2,2,4),(0,2,4,4),2),
 (b.annex_b_storage_heat_exchanger_value_w_k,(100,2,4),(100,4,4),2),
 (b.annex_b_collector_loop_pipe_heat_loss_coefficient_w_k,([2],[.5]),([4],[.5]),2),
 (b.annex_b_default_collector_loop_pipe_heat_loss_coefficient_w_k,(0,.5,2,4),(0,.5,4,4),2),
 (b.annex_b_collector_loop_efficiency,(.8,3,10,100),(.8,3,20,200),1),
 (b.annex_b_monthly_water_heating_heat_use_kwh,(31,2),(31,4),2),
 (b.annex_b_controller_power_source_literal_w,(1,10),(1,20),2),
 (b.annex_b_installed_collector_area_m2,(2,4),(4,4),2),
 (b.annex_b_collector_loop_mass_flow_kg_s,(.02,10),(.04,10),2),
 (f.annex_f_auxiliary_electricity_kwh_year,(40,0),(80,0),2),
 (f.annex_f_external_boiler_water_heating_efficiency,(10,10,1,0,0),(20,20,1,0,0),1),
 (f.annex_f_external_boiler_fuel_kwh_day,(10,10,0,80),(20,20,0,80),2),
 (f.annex_f_external_boiler_electricity_kwh_day,(1,.2),(2,.4),2),
 (f.annex_f_external_boiler_on_time_h_day,(10,10,0),(20,20,0),1),
 (f.annex_f_integrated_fuel_water_heating_efficiency,(.7,10,2,.5,40),(.7,20,4,.5,40),1),
 (f.annex_f_integrated_fuel_consumption_kwh_day,(10,.5),(20,.5),2),
 (f.annex_f_immersion_water_heating_efficiency,(),(),1),
 (f.annex_f_immersion_electricity_kwh_day,(10,),(20,),2),
]

@pytest.mark.parametrize('func,args1,args2,ratio', UNIT_CASES)
def test_annex_equation_unit_scaling(func,args1,args2,ratio):
    assert func(*args2)==pytest.approx(func(*args1)*ratio)

def test_empirical_storage_equation_unit_normalization():
    # Source form: (constant + coefficient * V^0.4) / 45, with V in litres.
    v=45.0
    assert a.annex_a_storage_heat_loss_coefficient_w_k(v,'typical')==pytest.approx((16.66+8.33*v**0.4)/45.0)
    assert b.annex_b_storage_heat_loss_coefficient_w_k(v,'worst')==pytest.approx((26.0+13.66*v**0.4)/45.0)

@pytest.mark.parametrize('func,args,_expected', NORMAL)
def test_annex_equation_sign(func,args,_expected):
    assert func(*args)>=0

def test_annex_equation_inventory_has_required_test_status_and_function():
    rows=list(csv.DictReader((ROOT/'audit_inventory/equation_inventory.csv').open(encoding='utf-8',newline='')))
    annex_impl=[r for r in rows if r['annex'] in {'A','B','F'} and r['implementation_status']=='implemented']
    assert len(annex_impl)==30
    assert all(r['test_status']=='tested_normal_boundary_unit_sign' for r in annex_impl)
    assert {r['equation_number'] for r in annex_impl} >= {f'(A.{i})' for i in range(1,11)} | {f'(B.{i})' for i in range(1,11)} | {'(F.1)','(F.2)','(F.3)','(F.4)','(F.5)','(F.6)','(F.7)','(F.8)','(F.9)'}

def test_source_unit_conflict_a8_b8_is_explicit():
    for func in (a.annex_a_controller_power_source_literal_w,b.annex_b_controller_power_source_literal_w):
        assert 'SOURCE CONFLICT' in func.__doc__
        assert 'does not invent' in func.__doc__ or 'no W/m²' in func.__doc__

def test_annex_b2_table_gap_is_not_filled_by_formula_implementation():
    table=b.get_annex_b_informative_table(2)
    assert table['worst']['a1_w_m2k'][3] is None
    assert table['source_complete'] is False

def test_annex_f_tables_f1_f3_exist_lookup_consistent():
    t1=f.get_annex_f_informative_table(1); t3=f.get_annex_f_informative_table(3)
    assert t1['complete'] is True
    assert t1['procedure'].endswith('annex_f_method2_prescribed_settings')
    assert len(t3['rows']['Average'])==12
    assert t3['rows']['Average']==[70,104,149,192,221,222,232,217,176,129,80,56]
    assert t3['rows']['Colder']==[22,75,124,192,234,237,238,181,120,64,23,13]
    assert t3['rows']['Warmer']==[128,137,182,227,248,268,268,263,243,175,126,109]

def test_annex_f_prescribed_settings_procedure():
    x=f.annex_f_method2_prescribed_settings(10,.8,3,'M','Average','HS')
    assert x['monthly_water_heating_use_kwh']==pytest.approx(30.5*.6*5.85*1.09)
    assert x['collector_loop_heat_loss_coefficient_w_k']==pytest.approx(9)
    assert x['collector_loop_efficiency_dimensionless']==pytest.approx(1-.8*3/100)
    assert x['solar_irradiance_w_m2'][0]==70

def test_annex_f_pump_rating_procedure():
    assert f.annex_f_rated_pump_power_w(100,'on_off')==100
    assert f.annex_f_rated_pump_power_w(100,'three_or_more_steps')==50
    assert f.annex_f_rated_pump_power_w(100,'continuous')==50
    with pytest.raises(ValueError): f.annex_f_rated_pump_power_w(100,'unknown')

def test_annex_f_backup_route_preserves_cross_reference_conflict():
    x=f.annex_f_backup_heater_route_evidence('integrated_electrical_immersion')
    assert x=={'printed_reference':'F.4.4','heading_consistent_reference':'F.4.5','set_formula_32_zero':False,'source_cross_reference_conflict':True}
    assert f.annex_f_backup_heater_route_evidence('solar_plus_backup_tested_with_storage')['set_formula_32_zero'] is True

def test_annex_f_duplicate_formula_f5_is_preserved_as_two_implemented_source_occurrences():
    rows=list(csv.DictReader((ROOT/'audit_inventory/equation_inventory.csv').open(encoding='utf-8',newline='')))
    f5=[r for r in rows if r['equation_number']=='(F.5)']
    assert len(f5)==2
    assert {r['implementation_status'] for r in f5}=={'implemented'}
    assert len({r['audit_id'] for r in f5})==2
    assert any(r['audit_id']=='EN15316-4-3-EQ-F5-HP-DUP' for r in f5)

def test_annex_f_smoke_schema_validator():
    data=json.loads((ROOT/'examples/annex_f_auxiliary_case.json').read_text(encoding='utf-8'))
    assert _validate_annex_equation_case(data)==[]
