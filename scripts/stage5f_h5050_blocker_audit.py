#!/usr/bin/env python3
"""Stage 5F independently classifies H5050 gate blockers; NEVER changes normative energy.
The Phase3.26 validator must have run first, even if it returned FAIL.
"""
from __future__ import annotations
import argparse, json, pathlib, re, sys

KNOWN = {
    '24': ('H5056_SOURCE_CONFLICT', 'AUD-H5056-001; AUD-H5056-003',
           'H5056 Annex C two-pipe vs Part2 method and pump heat-recovery boundary unresolved; no generic production substitution.'),
    '41': ('H5057_RLT_UPSTREAM_SOURCE_OPEN', 'EAW-H5057-XSTD-015',
           'H5057 RLT air/frost quantities not source-closed at H5056 boundary; demand source calculation/topology evidence.'),
    '42': ('H5056_AIR_HEATING_TOPOLOGY_MISSING', 'EAW-H5056-AIR-024',
           'Positive H5057 air-heating load requires explicit source-closed H5056 §11 air-heating topology.'),
    '43': ('H5058_ABSORPTION_SCENARIO_SOURCE_OPEN', 'H5050_SCENARIO_COMPLETENESS',
           'Four of six absorption-cooling H5050 scenarios remain source-open; evidence insufficient to infer missing parameters.'),
}

def main():
    pa = argparse.ArgumentParser()
    pa.add_argument('gate_dir', type=pathlib.Path)
    args = pa.parse_args()
    path = args.gate_dir
    report = json.loads((path / 'h5050-phase3.26-integrated-results.json').read_text())
    closure = json.loads((path / 'h5050-phase3.26-scenario-closure.json').read_text())
    cases = {str(x['Combination']):x for x in report['Cases']}
    summary = report['Summary']
    problems=[]
    for key in sorted(cases, key=int):
        c=cases[key]
        if not c['ImplementationResidualOpen']: continue
        kind, reference, need = KNOWN.get(key, ('UNKNOWN_REQUIRES_AUDIT','UNCLASSIFIED','New blocker; independent source audit required.'))
        evidence = [x for x in closure if str(x['Combination']) == key and not x['IsComplete']]
        problems.append(dict(combination=key,kind=kind,sourceReferences=reference,
                             resolutionRequirement=need,
                             executedScenarios=c['SixStateScenarioCount'],
                             completeScenarios=c['CompleteScenarioCount'],
                             evidence=[dict(scenario=x['Scenario'],note=x['CompletenessNote'],
                                            diagnostics=x['Diagnostics']) for x in evidence],
                             status='BLOCKED_NOT_RESOLVED'))
    # Preserve the independent formal status; never relabel blocked as PASS.
    assert summary['RegisteredCombinations']==13
    assert summary['IdentityFailed']==0
    assert summary['IdentityPassed']==summary['ExecutedBranches']*82
    for x in problems:
        assert x['evidence'],f"Missing physical blocker evidence for {x['combination']}"
    gstatus = 'PASS' if report['Passed'] and not problems else 'FAIL'
    result = dict(stage='5F',formalH5050Gate=gstatus,
                  executedCombinations=summary['ExecutedCombinations'],expectedCombinations=13,
                  executedScenarios=summary['ExecutedScenarios'],expectedScenarios=78,
                  passedIdentities=summary['IdentityPassed'],expectedIdentities=2132,
                  failedExecutedIdentities=summary['IdentityFailed'],
                  openCases=len(problems),blockers=problems,
                  noNormativeFormulaOverrides=True,noInventedSystemTopology=True,
                  noH5050TargetDerivedProductionValues=True,
                  statusBoundary='A correctly classified blocker is NOT a solved normative equation or a release gate PASS.')
    (path/'STAGE5F_H5050_BLOCKER_REGISTER.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n')
    md=['# Stage 5F — H5050 integrated gate / source blockers','',
        f'**Formal integrated status: {gstatus}**',
        f"Audited combinations: {summary['ExecutedCombinations']}/13. Executed scenarios: {summary['ExecutedScenarios']}/78. "
        f"Passed identities: {summary['IdentityPassed']}/2132; failed executed identities: {summary['IdentityFailed']}.",
        '', 'No blocked combination is counted as a successful normative calculation.',
        'The following observations are extracted from the real validator; not guessed from result totals.','']
    for x in problems:
        md += [f"## Combination {x['combination']} — {x['kind']}", '',
               f"References: `{x['sourceReferences']}`",'',
               f"Required to resolve: {x['resolutionRequirement']}", '',
               f"Executed states: {x['executedScenarios']}/6; complete: {x['completeScenarios']}/6", '']
        for e in x['evidence']:
            md.append(f"- {e['scenario']}: {e['note']}")
        md.append('')
    md += ['## Closure boundary', '',
           'Stage5F does not invent H5056 pump recovery, H5057 RLT closure, H5056 air-heating topology, or H5058 absorption carrier/operating mode.',
           'The original H5050 complete-release conditions, source constraints, and H5050-2 numerical acceptance are unmodified.', '']
    (path/'STAGE5F_H5050_BLOCKER_REPORT.md').write_text('\n'.join(md))
    print(f'Stage5F: H5050 {gstatus}, {len(problems)} open case(s), {summary["IdentityPassed"]} verified identities')
    return 0 if gstatus=='PASS' else 1

if __name__=='__main__': sys.exit(main())
