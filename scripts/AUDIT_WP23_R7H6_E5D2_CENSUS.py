#!/usr/bin/env python3
"""Recount actual current cases, independently of historical blocker registry labels."""
import collections,json,sys
from pathlib import Path
p=Path(sys.argv[1]); d=json.loads(p.read_text(encoding='utf-8-sig')); rows=d['cases']; s=d['summary']
status=collections.Counter(x['executionStatus'] for x in rows)
audit={'registered':len(rows),'complete_cases':status['EXECUTED_COMPLETE'],'partial_cases':status['EXECUTED_PARTIAL']+status['EXECUTED_INCOMPLETE_SCENARIO_SET'],'blocked_cases':sum(v for k,v in status.items() if k.startswith('BLOCKED')),'materialized_states':sum(x['scenarioCount'] for x in rows),'complete_states':sum(x['completeScenarioCount'] for x in rows),'strict_numeric_matches':sum(x['strictPart2Accepted'] for x in rows),'historical_registered_blockers':s['openBlockers'],'current_noncomplete_ids':[x['id'] for x in rows if x['executionStatus']!='EXECUTED_COMPLETE'],'strictly_unaccepted_ids':[x['id'] for x in rows if not x['strictPart2Accepted']]}
for a,b in [('registered','registered'),('complete_cases','executedComplete'),('partial_cases','executedPartial'),('blocked_cases','blocked'),('materialized_states','scenariosMaterialized'),('complete_states','completeScenarios'),('strict_numeric_matches','strictAccepted')]: assert audit[a]==s[b],(a,b)
assert len({x['id'] for x in rows})==len(rows)==44
print(json.dumps(audit,indent=2))
