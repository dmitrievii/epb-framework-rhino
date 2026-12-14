from __future__ import annotations
import ast, csv
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
ALLOWED={"implemented","implemented_as_data","implemented_as_validation_reference","no_code_informative","no_code_explanatory","external_reference_required","not_yet_implemented"}
REQUIRED={"audit_id","standard","clause","annex","page","equation_number","topic","normative_status","short_description","input_variables","output_variables","units","time_basis","planned_module","planned_function","implementation_status","test_status","validation_status","comments"}

def _rows():
    with (ROOT/"audit_inventory/equation_inventory.csv").open(encoding="utf-8",newline="") as f: return list(csv.DictReader(f))

def test_equation_inventory_has_required_columns_and_unique_ids():
    rows=_rows(); assert rows; assert REQUIRED <= set(rows[0]); ids=[r["audit_id"] for r in rows]; assert len(ids)==len(set(ids))

def test_equation_statuses_are_allowed():
    assert all(r["implementation_status"] in ALLOWED for r in _rows())

def test_main_formula_identifiers_and_suffixes_are_registered():
    nums={r["equation_number"] for r in _rows()}
    assert {f"({i})" for i in range(1,70)} <= nums
    assert {"(13a)","(32a)","(41b)"} <= nums

def test_annex_a_and_b_formula_census_repairs_are_registered():
    nums={r["equation_number"] for r in _rows()}
    assert {f"(A.{i})" for i in range(1,11)} <= nums
    assert {f"(B.{i})" for i in range(1,11)} <= nums

def test_all_main_formula_rows_are_implemented_in_v05():
    main=[r for r in _rows() if r['equation_number'].startswith('(') and r['equation_number'][1].isdigit()]
    blocked={r['equation_number'] for r in main if r['implementation_status']!='implemented'}
    assert blocked==set()

def test_implemented_rows_point_to_real_public_functions():
    for r in _rows():
        if r['implementation_status']!='implemented': continue
        path=ROOT/r['planned_module']; tree=ast.parse(path.read_text(encoding='utf-8'))
        funcs={n.name for n in tree.body if isinstance(n,(ast.FunctionDef,ast.AsyncFunctionDef))}
        assert r['planned_function'] in funcs, r['audit_id']

def test_no_not_yet_implemented_map_items_remain_in_v06():
    with (ROOT/'audit_inventory/implementation_map.csv').open(encoding='utf-8',newline='') as f: mp=list(csv.DictReader(f))
    ids={r['audit_id'] for r in mp if r['status']=='not_yet_implemented'}
    assert ids==set()
    resolved={r['audit_id'] for r in mp if r['status']=='no_code_explanatory'}
    assert 'EN15316-4-3-SRC-EQ-ANNEX-F-GAP' in resolved
