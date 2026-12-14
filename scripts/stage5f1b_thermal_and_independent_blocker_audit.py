#!/usr/bin/env python3
"""Stage 5F.1B. Physically derived demonstrator and independent evidence gate.

Never uses H5050-2 target numbers to choose an equation/temperature/pump/operating period.
Positive script PASS means diagnostic integrity, NOT full normative H5050 PASS.
"""
from __future__ import annotations
import argparse
import csv
import hashlib
import json
import math
from pathlib import Path

BASE_SHA = {
 'h5050-phase3.26-branch-comparison.csv':'51131374c7d6ab0a1a2d599113b82a57bc76ca62a960b71b9092d413cd283973',
 'h5050-phase3.26-residual-classification.csv':'c37e1923978d893dff7941dd25b647d89875c37b3e42f5919529170a071785d8',
}
OPEN = {'24':'PH53-BLOCKED','41':'XSTD-015','42':'AIR-024','43':'AUD-H5056-010'}

def physics_dispatch(steps, ua_w_k=10., cp_wh_kg_k=4186./3600.):
    source=heating=dhw=pipe=0.
    rows=[]
    for qh,qd,active in steps:
        assert qh>=0 and qd>=0 and active == (qh+qd>0)
        mh = qh*1000/(cp_wh_kg_k*(60-45)) if qh else 0
        md = qd*1000/(cp_wh_kg_k*(60-50)) if qd else 0
        tr=(mh*45+md*50)/(mh+md) if active else 20
        tm=(60+tr)/2 if active else 20
        qpipe=ua_w_k*(tm-20)/1000 if active else 0
        qsrc=qh+qd+qpipe
        assert math.isclose(qsrc-qh-qd-qpipe,0,abs_tol=1e-12)
        source+=qsrc;heating+=qh;dhw+=qd;pipe+=qpipe
        rows.append({'Q_heating_kWh':qh,'Q_DHW_kWh':qd,'operating':active,'return_mixed_C':tr,'common_pipe_mean_C':tm,'pipe_kWh':qpipe,'source_kWh':qsrc})
    assert math.isclose(source, heating+dhw+pipe,abs_tol=1e-12)
    return {'heating_kWh':heating,'DHW_kWh':dhw,'pipe_kWh':pipe,'source_kWh':source,'residual_kWh':source-heating-dhw-pipe,'intervals':rows}

def audit(gate:Path, destination:Path):
    report=json.loads((gate/'h5050-phase3.26-integrated-results.json').read_text())
    scenarios=json.loads((gate/'h5050-phase3.26-scenario-closure.json').read_text())
    assert report['Passed'] is False, 'Production source gate must not be auto-promoted.'
    assert report['Summary']['IdentityFailed']==0
    assert report['Summary']['ExecutedCombinations']==10
    assert report['Summary']['ExecutedScenarios']==60
    assert report['Summary']['IdentityPassed']==1640
    bycase={x['Combination']:x for x in scenarios if x['Combination'] in OPEN}
    assert all(c in bycase for c in OPEN)
    assert 'TOPO' not in bycase['24']['CompletenessNote'] or 'PH53-BLOCKED' in bycase['24']['CompletenessNote']
    for c,token in OPEN.items():
        assert any(token in x['CompletenessNote'] for x in scenarios if x['Combination']==c),f'Lost source blocker {c}'
    for code in ('PRE_BALANCE','MONTHLY_PROCESS_CHARACTERISTICS','NIGHT_VENTILATION_MONTHLY_USE_DAYS'):
        assert code in bycase['41']['CompletenessNote'], '41 prerequisite lost: '+code
    assert 'AirHeating topology is unassigned' in bycase['42']['CompletenessNote']
    v43=[x for x in scenarios if x['Combination']=='43']
    assert len(v43)==6 and sum(x['IsComplete'] for x in v43)==2
    for row in v43:
        if not row['IsComplete']:
            assert 'BASELINE_H5056_SOURCE_OPEN' in row['CompletenessNote']
            assert 'RERUN_H5056_SOURCE_OPEN' in row['CompletenessNote']
            assert 'AUD-H5056-010' in row['CompletenessNote']
    parity=[]
    for name,exp in BASE_SHA.items():
        sha=hashlib.sha256((gate/name).read_bytes()).hexdigest()
        assert sha==exp, f'H5050 carrier/residual energy mutated unexpectedly in {name}'
        parity.append({'file':name,'sha256':sha,'byte_identical_to_stage5f1':True})
    sequential=physics_dispatch([(1,0,True),(0,1,True)])
    simultaneous=physics_dispatch([(1,1,True),(0,0,False)])
    assert math.isclose(sequential['pipe_kWh'],.675,abs_tol=1e-12)
    assert math.isclose(simultaneous['pipe_kWh'],.340,abs_tol=1e-12)
    assert max(x['source_kWh'] for x in sequential['intervals'])<=2.5
    assert max(x['source_kWh'] for x in simultaneous['intervals'])<=2.5
    annexc_illustration=10*((60+(45+50)/2)/2-20)*2/1000
    full_time_max=10*((60+50)/2-20)*2/1000
    part2_runtime=2/(2.5*2-full_time_max)
    part2_illustration=full_time_max*part2_runtime
    assert math.isclose(annexc_illustration,.675,abs_tol=1e-12)
    assert math.isclose(part2_illustration,.32558139534883723,abs_tol=1e-12)
    evidence={
      'schema':'EPB-STAGE5F1B-CONDITIONED-SOURCE-ADJUDICATION-v1',
      'formal_h5050_gate':'FAIL',
      'topology24':{'status':'CONFIRMED_FUNCTIONAL_ONLY','source':'H5056-1 2025 §8.3 Annex C; H5056-2 2025 §5.1.8 Table 18, §5.2.17','shared_pipes_owner':'DHW_DISTRIBUTION_ONLY','local_heating_branches':'HEATING_DISTRIBUTION','DHW_tank':'INDIRECT','DHW_potable_recirculation':True,'pump_count':None,'pump_device_ids':None,'controller':None},
      'physical_audit':{'example':'SYNTHETIC_NON_NORMATIVE_IDENTIFIABILITY_TEST','water_cp_Wh_per_kgK':4186/3600,'shared_pipe_UA_W_per_K':10.0,'fixed_supply_C':60.0,'return_heating_C':45.0,'return_DHW_C':50.0,'ambient_C':20.0,'nominal_exchanger_power_kW':2.5,'sequential':sequential,'simultaneous':simultaneous,'illustrative_AnnexC_kWh':annexc_illustration,'illustrative_Part2_fixed_point_runtime_fraction':part2_runtime,'illustrative_Part2_kWh':part2_illustration,'proof':'Identical useful monthly heating/DHW and equipment limits admit distinct source-closed operating schedules with unequal pipe heat transfer. A first-law ledger holds for both; monthly demand does not select the schedule.'},
      'cross_standard':[
       {'combination':'41','case':'NWG-V1-H5058-V2 / H5057-2 ventilation variant 4','status':'SOURCE_OPEN','observed_missing':['PRE_BALANCE','MONTHLY_PROCESS_CHARACTERISTICS','NIGHT_VENTILATION_MONTHLY_USE_DAYS'],'requirement':'Resolve explicit H5057-1 Tables 7-18 characteristic row/interpolation, prebalance inputs and monthly night-ventilation use-days; no 73%-50% adjacent-table substitution.'},
       {'combination':'42','case':'NWG-V1-H5058-V3 / H5057-2 ventilation variant 3','status':'SOURCE_OPEN','observed_missing':['H5056_AIR_HEATING_TOPOLOGY_UNASSIGNED'],'requirement':'H5056-1 §11 air-heating topology and coil/exchanger/recirculation evidence; H5057-2 states conditioning but no P&ID.'},
       {'combination':'43','case':'NWG-V1-H5058-V4 / H5056 Annex B absorption','status':'SOURCE_OPEN_4_OF_6','observed_missing':['AUD-H5056-010','BASELINE_H5056_SOURCE_OPEN','RERUN_H5056_SOURCE_OPEN'],'requirement':'Resolve H5056-1 temperature/day operating-period selection for shoulder months independently in both passes; preserve heat source carrier identity.'}
      ],
      'gate':{'executed_combinations':10,'expected_combinations':13,'executed_scenarios':60,'expected_scenarios':78,'passed_identities':1640,'expected_identities':2132,'failed_executed_identities':0},
      'numerical_parity':parity,
      'release_boundary':'No unsourced pumps, no inferred 41/42 topology, no guessed 43 shoulder periods, no H5050 production energy changes, no false closure.'
    }
    destination.mkdir(parents=True,exist_ok=True)
    (destination/'STAGE5F1B_SOURCE_AND_PHYSICAL_AUDIT.json').write_text(json.dumps(evidence,indent=2,ensure_ascii=False)+'\n')
    (destination/'STAGE5F1B_SOURCE_AND_PHYSICAL_AUDIT.md').write_text('\n'.join([
        '# Stage 5F.1B — Normative topological evidence and physical adjudication',
        '', '**H5050 integrated gate remains FAIL. This is a passed diagnostic integrity audit, not normative certification.**',
        '',f"Synthetic physically consistent example: sequential pipe loss {sequential['pipe_kWh']:.3f} kWh versus simultaneous {simultaneous['pipe_kWh']:.3f} kWh. Both have 1 kWh heating + 1 kWh DHW, 60°C common supply, and exchanger peak ≤2.5 kW.",
        f"Diagnostic Annex-C-weighted monthly illustration {annexc_illustration:.6f} kWh; Part-2 max/runtime fixed-point illustration {part2_illustration:.6f} kWh. Neither diagnostic is selectable in production.",
        '', '## Independent upstream blockers',
        '', '| Combination | Root | Current decision |','|---|---|---|',
        '|24|Annex C vs §5.2.17 time/temperature boundary; pump recovery ambiguous|Functional topology confirmed; no pump counts/control invented; blocked|',
        '|41|PRE_BALANCE / MONTHLY_PROCESS_CHARACTERISTICS / NIGHT_VENTILATION_MONTHLY_USE_DAYS|Source-open until exact RLT row/periods exist|',
        '|42|H5056 §11 AirHeating topology absent|Source-open, do not use generic efficiency proxy|',
        '|43|AUD-H5056-010 in both absorption passes|Four of six scenarios source-open|',
        '', '## H5050 numerical regression', '',
        f"10/13 combinations; 60/78 scenarios; 1640/2132 identities; 0 failures among executed identities. Both carrier/residual CSV files byte-identical to Stage5F1.",
        '', 'No licensed standards are embedded.'
    ])+'\n')
    print('STAGE5F1B SOURCE+PHYSICAL AUDIT PASS | H5050 formal gate FAIL expected | energy CSV parity PASS | four source blockers intact')
    return evidence

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('gate_dir',type=Path);p.add_argument('destination',type=Path);a=p.parse_args();audit(a.gate_dir,a.destination)
