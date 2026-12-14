from __future__ import annotations
import csv, json
from pathlib import Path
import pytest
from standard_core.tables import get_main_method_table
from standard_core.application_data import get_annex_a_application_table
from standard_core.informative_defaults import get_annex_b_informative_table, get_annex_c_informative_table
from standard_core.annex_f import get_annex_f_informative_table
ROOT=Path(__file__).resolve().parents[1]

def _j(name): return json.loads((ROOT/"data"/name).read_text(encoding="utf-8"))

def test_main_tables_6_to_29_exist():
    payload=_j("main_method_tables.json"); assert set(payload["tables"])=={str(i) for i in range(6,30)}

def test_main_table_lookup_and_constant():
    assert get_main_method_table(18)["rows"][0]=={"name":"Water specific heat","symbol":"cw","unit":"J/(kg K)","value":4186}
    assert get_main_method_table(28)["rows"][0]["minimum"]==0.04

def test_main_table_consistency_ranges():
    t10=get_main_method_table(10); by={r["symbol"]:r for r in t10["rows"]}; assert by["a1"]["maximum"]==100; assert by["a2"]["maximum"]==10
    t16=get_main_method_table(16); az=[r for r in t16["rows"] if r["symbol"]=="alpha_sol;ori"][0]; assert az["minimum"]==0 and az["maximum_exclusive"]==360

def test_annex_a_does_not_fallback_to_annex_b():
    a=_j("annex_a_application_data.json"); assert a["automatic_fallback_to_annex_b"] is False
    assert "A.25" in a["external_application_choice_tables"]
    with pytest.raises(KeyError): get_annex_a_application_table(25)
    assert get_annex_b_informative_table(25)["values"]["theta_W_srv_c"]==40

def test_annex_a_populated_load_profiles():
    a24=get_annex_a_application_table(24); assert a24["profiles"]["S"]["daily_kwh"]==2.10; assert len(a24["profiles"]["XXL"]["monthly_kwh"])==12

def test_annex_a_identifier_lookup():
    assert {r["code"] for r in get_annex_a_application_table(7)["rows"]}=={"SHS","WHS","COMBI"}

def test_annex_b_lookup_and_informative_guard():
    b=_j("annex_b_informative_defaults.json"); assert b["informative_only"] is True and b["automatic_application"] is False
    assert get_annex_b_informative_table(19)["values"]["f_app"]==1.08
    assert get_annex_b_informative_table(2)["worst"]["a1_w_m2k"][3] is None
    assert len(get_annex_b_informative_table(22)["locations"]["Ecodesign / energy label (EU)"])==12

def test_annex_b_default_consistency():
    assert get_annex_b_informative_table(12)["values"]=={"eta_loop_typical":0.9,"eta_loop_worst":0.8}
    assert get_annex_b_informative_table(17)["values"]=={"HS":1.0,"NHS":0.5,"OUT":0.0}
    assert get_annex_b_informative_table(23)["default_cold_water_if_location_unavailable_c"]==10.0

def test_annex_b_climate_rows_are_12_months():
    t=get_annex_b_informative_table(23); assert len(t["months"])==12; assert all(len(v["outside_monthly_c"])==12 for v in t["locations"].values())

def test_annex_b_load_profile_monthly_values_follow_source_relation_rounding():
    t=get_annex_b_informative_table(24); days=[31,28,31,30,31,30,31,31,30,31,30,31]
    for p,v in t["profiles"].items():
        for d,reported in zip(days,v["monthly_kwh"]):
            assert abs(reported - d*0.6*v["daily_kwh"]) <= 0.15

def test_annex_c_pv_reference_values():
    c1=get_annex_c_informative_table(1); assert [r["Esol_hor"] for r in c1["rows"]]==[1500,1350,1250,1150,1050]
    c2=get_annex_c_informative_table(2); assert c2["f_tlt_by_zone_tilt_deg"]["PV1"]["30"][2]==1.15
    c4=get_annex_c_informative_table(4); assert [r["f_perf"] for r in c4["rows"]]==[0.76,0.80,0.82]

def test_annex_c_preserves_source_range_tension():
    c3=get_annex_c_informative_table(3); other=[r for r in c3["rows"] if r["module_type"]=="Other thin film layers"][0]; assert other["value"]==0.035
    assert other["value"] < get_main_method_table(28)["rows"][0]["minimum"]

def test_annex_f_selected_reference_tables():
    assert get_annex_f_informative_table(2)["rows"]["M"]==5.85
    assert len(get_annex_f_informative_table(4)["rows"]["Average"])==12
    assert get_annex_f_informative_table(5)["rows"][0]["f"]==0.919
    assert get_annex_f_informative_table(6)["rows"][0]["minimum_volume_55c_l"]==87

def test_remaining_incomplete_reference_tables_and_resolved_f3_status():
    rows=list(csv.DictReader((ROOT/"audit_inventory"/"table_inventory.csv").open(encoding="utf-8",newline=""))); by={r["table_number"]:r for r in rows}
    assert by["B.2"]["implementation_status"]=="implemented_as_data"; assert by["B.22"]["implementation_status"]=="implemented_as_data"; assert by["F.3"]["implementation_status"]=="implemented_as_data"

def test_every_implemented_as_data_table_has_lookup_surface():
    rows=list(csv.DictReader((ROOT/"audit_inventory"/"table_inventory.csv").open(encoding="utf-8",newline="")))
    for r in rows:
        if r["implementation_status"]!="implemented_as_data": continue
        n=r["table_number"]
        if n.isdigit(): assert get_main_method_table(int(n))
        elif n.startswith("A."): assert get_annex_a_application_table(int(n.split('.')[1]))
        elif n.startswith("B."): assert get_annex_b_informative_table(int(n.split('.')[1]))
        elif n.startswith("C."): assert get_annex_c_informative_table(int(n.split('.')[1]))
        elif n.startswith("F."): assert get_annex_f_informative_table(int(n.split('.')[1]))

def test_every_implemented_as_data_table_has_required_test_status():
    rows=list(csv.DictReader((ROOT/"audit_inventory"/"table_inventory.csv").open(encoding="utf-8",newline="")))
    assert all(r["test_status"]=="tested_existence_lookup_consistency" for r in rows if r["implementation_status"]=="implemented_as_data")
