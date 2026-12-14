#!/usr/bin/env python3
"""Independently reconcile two real census exports; no target values used in production."""
import collections, json, sys
from pathlib import Path
old,new=(json.loads(Path(p).read_text(encoding='utf-8-sig')) for p in sys.argv[1:3])
assert old['oracleEdition']=='2025-10-15' and new['oracleEdition']=='2026-11-01'
checks={}
for d in (old,new):
    rows=d['cases']; s=d['summary']; status=collections.Counter(r['executionStatus'] for r in rows)
    assert len({r['id'] for r in rows})==len(rows)==44
    assert s['registered']==44 and s['executedComplete']==status['EXECUTED_COMPLETE']
    assert s['executedPartial']==status['EXECUTED_PARTIAL']+status['EXECUTED_INCOMPLETE_SCENARIO_SET']
    assert s['blocked']==sum(n for k,n in status.items() if k.startswith('BLOCKED'))
    assert s['scenariosMaterialized']==sum(r['scenarioCount'] for r in rows)
    assert s['completeScenarios']==sum(r['completeScenarioCount'] for r in rows)
    assert s['strictAccepted']==sum(r['strictPart2Accepted'] for r in rows)
    assert s['openBlockers']==sum(r['blockerOpen'] for r in rows)
    checks[d['oracleEdition']]=s
ob={(b['id'],b['climate']):b for b in old['branches']}; nb={(b['id'],b['climate']):b for b in new['branches']}
assert ob.keys()==nb.keys()
changes=[]
for k,b in nb.items():
    assert b['actual']==ob[k]['actual'], k
    for m,v in b['target'].items():
        prev=ob[k]['target'][m]
        if v!=prev: changes.append(dict(combination=k[0],climate=k[1],metric=m,previous=prev,current=v))
assert changes==[dict(combination='35-with-storage-and-solar-mandate',climate='reference',metric='eeb',previous=22.77,current=21.35)]
print(json.dumps(dict(editions=checks,identical_calculated_branches=len(nb),identical_calculated_metrics=5*len(nb),changed_targets=changes,passed=True),indent=2))
