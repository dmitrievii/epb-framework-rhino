from __future__ import annotations
import csv, json
from pathlib import Path
import pytest
from standard_core.companion_tr_validation import (
    compare_to_source_display_precision,
    replay_companion_tr_method2_example,
    replay_companion_tr_method3_example,
    run_companion_tr_validation,
)
from standard_core.quality_control import build_clause7_quality_control_report
from standard_core.schema_validation import _validate_companion_tr_validation_case
ROOT=Path(__file__).resolve().parents[1]


def test_display_precision_comparison_has_no_normative_tolerance():
    r=compare_to_source_display_precision(1.234,1.23,2)
    assert r['display_precision_match'] is True
    assert r['tolerance'] is None and r['normative_acceptance_claimed'] is False
    assert compare_to_source_display_precision(-1.234,-1.23,2)['display_precision_match'] is True
    assert compare_to_source_display_precision(1.236,1.23,2)['display_precision_match'] is False
    with pytest.raises(ValueError): compare_to_source_display_precision(1,1,-1)


def test_method2_example1_replays_visible_invariants_and_exposes_hloop_vsto_conflicts():
    r=replay_companion_tr_method2_example('example_1',ROOT)
    assert r['pass_fail']=='NOT_ASSESSED_NO_SOURCE_TOLERANCE'
    assert r['calculated_values']['collector_area_m2']==pytest.approx(4.0)
    assert r['calculated_values']['solar_storage_volume_l']==pytest.approx(150.0)
    assert r['input']['printed_solar_storage_volume_l']==365.0
    assert r['calculated_values']['storage_capacity_correction_factor']==pytest.approx(2**0.25)
    assert r['calculated_values']['collector_loop_heat_loss_coefficient_w_m2k']==pytest.approx(5.65)
    byq={x['quantity']:x for x in r['errors']}
    assert byq['collector_area']['display_precision_match'] is True
    assert byq['storage_capacity_correction_factor']['display_precision_match'] is True
    assert byq['collector_loop_heat_loss_coefficient']['display_precision_match'] is False
    assert byq['solar_storage_volume']['display_precision_match'] is False
    assert byq['Jan.Y']['display_precision_match'] is True
    assert byq['Jan.solar_auxiliary_energy']['display_precision_match'] is True


def test_method2_example2_replays_backup_storage_loss_but_final_standard_y_differs():
    r=replay_companion_tr_method2_example('example_2',ROOT)
    assert r['calculated_values']['backup_storage_fraction']==pytest.approx(0.4)
    assert r['calculated_values']['solar_storage_volume_l']==pytest.approx(120.0)
    assert r['calculated_values']['storage_capacity_correction_factor']==pytest.approx((300/120)**0.25)
    byq={x['quantity']:x for x in r['errors']}
    assert byq['Jan.backup_storage_heat_loss']['display_precision_match'] is True
    assert byq['Jan.Y']['display_precision_match'] is False
    assert byq['Jan.solar_auxiliary_energy']['display_precision_match'] is True


def test_method3_final_rows_replay_core_equations_and_auxiliary_conflict():
    r=replay_companion_tr_method3_example(ROOT)
    assert r['pass_fail']=='NOT_ASSESSED_NO_SOURCE_TOLERANCE'
    by={(x['step'],x['quantity']):x for x in r['errors']}
    for step in (8,9,11,12,13,14,15):
        assert by[(step,'T_star')]['display_precision_match'] is True
        assert by[(step,'collector_efficiency')]['display_precision_match'] is True
        assert by[(step,'collector_absorber_heat')]['display_precision_match'] is True
        assert by[(step,'collector_heat_output')]['display_precision_match'] is True
        assert by[(step,'collector_loop_heat_loss')]['display_precision_match'] is True
    assert by[(8,'collector_loop_heat_output')]['display_precision_match'] is True
    assert by[(15,'collector_loop_heat_output')]['display_precision_match'] is True
    assert by[(8,'auxiliary_energy')]['display_precision_match'] is False
    assert by[(15,'auxiliary_energy')]['display_precision_match'] is False
    assert r['calculated_values']['formula_58_transition_diagnostics'][0]['tolerance'] is None


def test_companion_tr_report_preserves_no_results_and_conflicts():
    report=run_companion_tr_validation(ROOT)
    assert report['status']=='COMPANION_TR_REFERENCE_REPLAYED_SOURCE_CONFLICTS_NO_NORMATIVE_TOLERANCE'
    assert report['source_validation_results_clause_12']=='No results are available.'
    assert len(report['cases'])==3
    assert all(c['pass_fail']=='NOT_ASSESSED_NO_SOURCE_TOLERANCE' and c['tolerance'] is None for c in report['cases'])
    ids={x['id'] for x in report['cross_document_conflicts']}
    assert {'TR-M2-HLOOP','TR-M3-AUX-BRANCH','TR-M3-AUX-UNIT','TR-NO-VALIDATION-RESULTS'} <= ids


def test_clause7_methods2_3_accept_local_tr_reference_but_require_review():
    report=run_companion_tr_validation(ROOT)
    for method in (2,3):
        case=next(c for c in report['cases'] if c['method_number']==method)
        qc=build_clause7_quality_control_report(method,{'in':1},{'out':2},{'technical_report_validation':{'reference':case['reference'],'pass_fail':case['pass_fail']}})
        assert qc['status']=='validation_reference_available_review_required'
        assert not qc['missing_external_evidence']
        assert qc['review_required']


def test_tr_source_manifest_and_reference_inventory():
    manifest=json.loads((ROOT/'audit_inventory/source_manifest.json').read_text(encoding='utf-8'))
    tr=manifest['companion_technical_report']
    assert tr['sha256']=='9df759c6217660e3cc7db9c009f5c621c201d4136cf8b10c65844bc73bdc4c52'
    assert tr['source_size_bytes']==1619518 and tr['pdf_pages']==48 and tr['embedded_in_package'] is False
    with (ROOT/'audit_inventory/companion_tr_reference_inventory.csv').open(encoding='utf-8',newline='') as f: rows=list(csv.DictReader(f))
    assert any(x['audit_id']=='CEN-TR15316-6-6-TBL-7' and x['status']=='implemented_as_validation_reference' for x in rows)
    assert any(x['audit_id']=='CEN-TR15316-6-6-CL-12' and x['status']=='no_code_explanatory' for x in rows)


def test_tr_external_reference_resolved_but_spreadsheets_remain_external():
    with (ROOT/'audit_inventory/implementation_map.csv').open(encoding='utf-8',newline='') as f: rows={r['audit_id']:r for r in csv.DictReader(f)}
    assert rows['EN15316-4-3-EXT-TR-VALIDATION']['status']=='implemented_as_validation_reference'
    assert rows['EN15316-4-3-EXT-TR-SPREADSHEETS']['status']=='external_reference_required'
    assert rows['EN15316-4-3-TR-M2-VALIDATION-REFERENCE']['status']=='implemented_as_validation_reference'
    assert rows['EN15316-4-3-TR-M3-VALIDATION-REFERENCE']['status']=='implemented_as_validation_reference'


def test_companion_tr_example_schema_validates():
    data=json.loads((ROOT/'examples/companion_tr_validation_case.json').read_text(encoding='utf-8'))
    assert _validate_companion_tr_validation_case(data)==[]
    assert data['package_version']=='v0.8_companion_TR_validation_and_external_reference_resolution'
