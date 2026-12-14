#!/usr/bin/env python3
"""Regression/negative controls for Stage5F1 independent evidence audit."""
import json
import shutil
import sys
import tempfile
import unittest
from pathlib import Path

ROOT=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(ROOT/'scripts'))
from stage5f1_source_blocker_resolution import run

class SourceAuditTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.current=ROOT/'artifacts/stage5f1-gate'
        cls.previous=ROOT/'validation/H5050_2_2025/stage5f1_immutable_numeric_baseline.json'
        if not cls.previous.is_file():
            raise unittest.SkipTest('External Stage5F baseline artifact not mounted')

    def test_fresh_evidence_verified_no_promotion(self):
        with tempfile.TemporaryDirectory() as tmp:
            result=run(self.current,self.previous,Path(tmp))
            self.assertEqual(result['formal_gate'],'FAIL')
            self.assertEqual(result['observed_counts']['source_open_cases'],['24','41','42','43'])
            self.assertTrue(all(p['identical'] for p in result['unchanged_numerical_outputs']))

    def test_tampering_cannot_make_absorption_complete(self):
        with tempfile.TemporaryDirectory() as tmp:
            p=Path(tmp);cp=p/'source';cp.mkdir()
            for name in ('h5050-phase3.26-scenario-closure.json','h5050-phase3.26-integrated-results.json','h5050-phase3.26-branch-comparison.csv','h5050-phase3.26-residual-classification.csv'):
                shutil.copy2(self.current/name,cp/name)
            rows=json.loads((cp/'h5050-phase3.26-scenario-closure.json').read_text())
            r=next(x for x in rows if x['Combination']=='43' and x['Scenario']=='RealSiteClimate')
            r['IsComplete']=True
            (cp/'h5050-phase3.26-scenario-closure.json').write_text(json.dumps(rows))
            with self.assertRaises(AssertionError):run(cp,self.previous,p/'out')

    def test_missing_upstream_evidence_is_error(self):
        with tempfile.TemporaryDirectory() as tmp:
            p=Path(tmp);cp=p/'source';cp.mkdir()
            for name in ('h5050-phase3.26-scenario-closure.json','h5050-phase3.26-integrated-results.json','h5050-phase3.26-branch-comparison.csv','h5050-phase3.26-residual-classification.csv'):
                shutil.copy2(self.current/name,cp/name)
            rows=json.loads((cp/'h5050-phase3.26-scenario-closure.json').read_text())
            r=next(x for x in rows if x['Combination']=='43' and x['Scenario']=='RealSiteClimate')
            r['CompletenessNote']=r['CompletenessNote'].replace('AUD-H5056-010','')
            (cp/'h5050-phase3.26-scenario-closure.json').write_text(json.dumps(rows))
            with self.assertRaises(AssertionError):run(cp,self.previous,p/'out')

    def test_numerical_results_cannot_change_silently(self):
        with tempfile.TemporaryDirectory() as tmp:
            p=Path(tmp);cp=p/'source';cp.mkdir()
            for name in ('h5050-phase3.26-scenario-closure.json','h5050-phase3.26-integrated-results.json','h5050-phase3.26-branch-comparison.csv','h5050-phase3.26-residual-classification.csv'):
                shutil.copy2(self.current/name,cp/name)
            with open(cp/'h5050-phase3.26-branch-comparison.csv','a') as f:f.write('UNEXPECTED_CHANGE\n')
            with self.assertRaises(AssertionError):run(cp,self.previous,p/'out')

if __name__=='__main__':unittest.main()
