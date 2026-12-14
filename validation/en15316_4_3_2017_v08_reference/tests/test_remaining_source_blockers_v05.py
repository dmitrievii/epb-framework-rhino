from __future__ import annotations
import csv
import math
from pathlib import Path
import pytest

from standard_core.solar_thermal_method2 import solar_storage_heat_loss_kwh
from standard_core.solar_thermal_method3 import (
    iterated_average_collector_temperature_c,
    controller_auxiliary_energy_kwh,
    controller_and_pump_auxiliary_energy_kwh,
    method3_auxiliary_energy_kwh,
)
from standard_core.annex_f import annex_f_external_heat_pump_water_heating_efficiency
from standard_core.informative_defaults import (
    get_annex_b_informative_table,
    get_annex_b_collector_efficiency_default,
)

ROOT = Path(__file__).resolve().parents[1]

# Formula (38): normal, zero/boundary, unit scaling/sign.
def test_formula_38_normal():
    assert solar_storage_heat_loss_kwh(2, 200, 300, 20, 60, 0.5, 15, 720) == pytest.approx(12.0)

def test_formula_38_boundary_zero_fraction_and_zero_volume_guard():
    assert solar_storage_heat_loss_kwh(2, 200, 300, 20, 60, 0.0, 15, 720) == 0.0
    with pytest.raises(ValueError): solar_storage_heat_loss_kwh(2, 200, 0, 20, 60, 0.5, 15, 720)

def test_formula_38_unit_scaling_and_sign():
    base=solar_storage_heat_loss_kwh(2,200,300,20,60,0.5,15,720)
    assert solar_storage_heat_loss_kwh(2,200,300,20,60,0.5,15,1440)==pytest.approx(2*base)
    assert solar_storage_heat_loss_kwh(2,200,300,20,60,0.5,50,720) < 0

# Formula (58): normal, zero/boundary, unit/sign.
def test_formula_58_normal_one_hour_unit_normalized():
    expected=(20+22)/2 + 1*1000/(0.1*4186*2)
    assert iterated_average_collector_temperature_c(20,22,1,0.1,4186)==pytest.approx(expected)

def test_formula_58_boundary_zero_output_and_zero_denominator():
    assert iterated_average_collector_temperature_c(20,22,0,0.1,4186)==pytest.approx(21)
    with pytest.raises(ValueError): iterated_average_collector_temperature_c(20,22,1,0,4186)
    with pytest.raises(ValueError): iterated_average_collector_temperature_c(20,22,1,0.1,0)

def test_formula_58_unit_conversion_and_sign():
    # 1 kWh = 3.6e6 J and one hour at 0.1 kg/s = 360 kg.
    direct=(20+22)/2 + 3_600_000/(0.1*3600*4186*2)
    assert iterated_average_collector_temperature_c(20,22,1,0.1,4186)==pytest.approx(direct)
    assert iterated_average_collector_temperature_c(20,22,-1,0.1,4186) < 21

# Formula (59).
def test_formula_59_normal(): assert controller_auxiliary_energy_kwh(10,1)==pytest.approx(0.01)
def test_formula_59_boundary_zero(): assert controller_auxiliary_energy_kwh(0,1)==0
def test_formula_59_unit_and_sign():
    assert controller_auxiliary_energy_kwh(1000,1)==pytest.approx(1.0)
    assert controller_auxiliary_energy_kwh(-10,1)==pytest.approx(-0.01)

# Formula (60).
def test_formula_60_normal(): assert controller_and_pump_auxiliary_energy_kwh(10,40,1)==pytest.approx(0.05)
def test_formula_60_boundary_zero(): assert controller_and_pump_auxiliary_energy_kwh(0,0,1)==0
def test_formula_60_unit_and_sign():
    assert controller_and_pump_auxiliary_energy_kwh(500,500,1)==pytest.approx(1.0)
    assert controller_and_pump_auxiliary_energy_kwh(-10,0,1)==pytest.approx(-0.01)

def test_method3_auxiliary_branch_preserves_source_zero_condition():
    assert method3_auxiliary_energy_kwh(0,10,40,1)==pytest.approx(0.05)
    assert method3_auxiliary_energy_kwh(0.001,10,40,1)==pytest.approx(0.01)

# Duplicate Annex F Formula (F.5): normal, zero/boundary, units/sign sensitivity.
def test_annex_f_heat_pump_duplicate_f5_normal():
    assert annex_f_external_heat_pump_water_heating_efficiency(10,3,0.919,2.5,0.1)==pytest.approx(28.5/25.375)

def test_annex_f_heat_pump_duplicate_f5_boundary():
    assert annex_f_external_heat_pump_water_heating_efficiency(0,3,0.919,2.5,0.1)==0
    with pytest.raises(ValueError): annex_f_external_heat_pump_water_heating_efficiency(0,3,0.919,2.5,0)

def test_annex_f_heat_pump_duplicate_f5_unit_and_sign_sensitivity():
    base=annex_f_external_heat_pump_water_heating_efficiency(10,3,0.919,2.5,0.1)
    assert annex_f_external_heat_pump_water_heating_efficiency(10,6,0.919,2.5,0.1)==pytest.approx(2*base)
    assert annex_f_external_heat_pump_water_heating_efficiency(10,3,0.919,2.5,0.2) < base

# Table B.2 faithful source omission.
def test_table_b2_exists_and_lookup_surface_is_explicit():
    t=get_annex_b_informative_table(2)
    assert t['columns']==['unglazed','glazed','evacuated_tubular_circular','evacuated_tubular_flat']
    assert t['source_complete'] is False
    assert t['worst']['a1_w_m2k']==[20.0,6.0,3.0,None]
    assert get_annex_b_collector_efficiency_default('a1_w_m2k','glazed','typical')==3.5

def test_table_b2_missing_source_cell_never_becomes_a_default():
    with pytest.raises(ValueError, match='source cell is unavailable'):
        get_annex_b_collector_efficiency_default('a1_w_m2k','evacuated_tubular_flat','worst')

def test_table_b2_consistency_all_other_vectors_have_four_columns():
    t=get_annex_b_informative_table(2)
    assert all(len(vals)==4 for case in ('typical','worst') for vals in t[case].values())

# Table B.22 source closure and cross-check against Annex F.3 Average.
def test_table_b22_exists_and_has_all_eight_locations():
    t=get_annex_b_informative_table(22)
    assert len(t['months'])==12 and len(t['locations'])==8
    assert t['locations']['Ecodesign / energy label (EU)']==[70,104,149,192,221,222,232,217,176,129,80,56]

def test_table_b22_cross_checks_annex_f3_average():
    import json
    f=json.loads((ROOT/'data/annex_f_reference.json').read_text(encoding='utf-8'))
    assert get_annex_b_informative_table(22)['locations']['Ecodesign / energy label (EU)']==f['tables']['F.3']['rows']['Average']

def test_table_b22_all_rows_have_twelve_months():
    t=get_annex_b_informative_table(22)
    assert all(len(v)==12 for v in t['locations'].values())

# Inventory closure for numbered equations/tables while preserving external source defect.
def test_all_registered_equations_are_implemented_in_v05():
    rows=list(csv.DictReader((ROOT/'audit_inventory/equation_inventory.csv').open(encoding='utf-8',newline='')))
    assert rows and all(r['implementation_status']=='implemented' for r in rows)

def test_no_registered_table_is_not_yet_implemented_in_v05():
    rows=list(csv.DictReader((ROOT/'audit_inventory/table_inventory.csv').open(encoding='utf-8',newline='')))
    assert not [r for r in rows if r['implementation_status']=='not_yet_implemented']

def test_b2_source_omission_remains_external_reference_blocker_in_map():
    rows=list(csv.DictReader((ROOT/'audit_inventory/implementation_map.csv').open(encoding='utf-8',newline='')))
    by={r['audit_id']:r for r in rows}
    assert by['EN15316-4-3-SRC-TBL-B02-CELL']['status']=='external_reference_required'
