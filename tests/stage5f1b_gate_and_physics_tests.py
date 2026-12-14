#!/usr/bin/env python3
"""Independent Stage5F1B test suite: pass and deliberate falsification tests."""
import importlib.util
import json
import shutil
import sys
import tempfile
import unittest
from pathlib import Path

ROOT=Path(__file__).resolve().parents[1]
SRC=ROOT/'scripts'/'stage5f1b_thermal_and_independent_blocker_audit.py'
SPEC=importlib.util.spec_from_file_location('stage5f1b',SRC)
MOD=importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(MOD)
INPUT=ROOT/'artifacts'/'stage5f1b-gate'

class SourceIntegrityTests(unittest.TestCase):
    def prepare(self):
        temp=tempfile.TemporaryDirectory(prefix='stage5f1b-')
        source=Path(temp.name)/'source';output=Path(temp.name)/'output'
        source.mkdir()
        for name in ('h5050-phase3.26-integrated-results.json','h5050-phase3.26-scenario-closure.json', *MOD.BASE_SHA):
            shutil.copy2(INPUT/name,source/name)
        return temp,source,output
    def test_valid_audit_preserves_unclosed_status(self):
        temp,source,out=self.prepare()
        try:
            result=MOD.audit(source,out)
            self.assertEqual(result['formal_h5050_gate'],'FAIL')
            self.assertIsNone(result['topology24']['pump_count'])
            self.assertAlmostEqual(result['physical_audit']['sequential']['pipe_kWh'],0.675)
            self.assertAlmostEqual(result['physical_audit']['simultaneous']['pipe_kWh'],0.34)
        finally:temp.cleanup()
    def test_tampered_carrier_energy_rejected(self):
        temp,source,out=self.prepare()
        try:
            p=source/'h5050-phase3.26-branch-comparison.csv'
            p.write_bytes(p.read_bytes()+b'\nFAKE_KWH,123\n')
            with self.assertRaises(AssertionError):MOD.audit(source,out)
        finally:temp.cleanup()
    def test_forced_completeness_rejected(self):
        temp,source,out=self.prepare()
        try:
            p=source/'h5050-phase3.26-scenario-closure.json'; rows=json.loads(p.read_text())
            next(x for x in rows if x['Combination']=='43' and not x['IsComplete'])['IsComplete']=True
            p.write_text(json.dumps(rows))
            with self.assertRaises(AssertionError):MOD.audit(source,out)
        finally:temp.cleanup()
    def test_lost_h5057_source_detail_rejected(self):
        temp,source,out=self.prepare()
        try:
            p=source/'h5050-phase3.26-scenario-closure.json'; rows=json.loads(p.read_text())
            row=next(x for x in rows if x['Combination']=='41')
            row['CompletenessNote']=row['CompletenessNote'].replace('NIGHT_VENTILATION_MONTHLY_USE_DAYS','SILENT_DEFAULT')
            p.write_text(json.dumps(rows))
            with self.assertRaises(AssertionError):MOD.audit(source,out)
        finally:temp.cleanup()

if __name__=='__main__':unittest.main(verbosity=2)
