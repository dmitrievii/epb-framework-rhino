#!/usr/bin/env python3
"""Regression for the Repair10 Windows cold-load release-prefix failure (source-only)."""
from pathlib import Path
import json
import re
import sys

root=Path(__file__).resolve().parents[1]
code=(root/'tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs').read_text(encoding='utf-8')
snapshot=json.loads((root/'specification/phase7_23/phase7_23_12_repair10_complete_dhw_authoring_monolithic_component_snapshot.json').read_text(encoding='utf-8'))
old=(root/'specification/phase7_23/phase7_23_12_stage_e_rc1_palette_coldload_monolithic_component_snapshot.json')
old_snapshot=json.loads(old.read_text(encoding='utf-8'))
checks={
  'repair10 snapshot path selectable':'File.Exists(phase72312Repair10Census) ? phase72312Repair10Census' in code,
  'repair10-specific release prefix branch':bool(re.search(r'var expectedPrefix = string.Equals\(censusPath, phase72312Repair10Census, StringComparison.Ordinal\)\s*\?\s*"([^"]+)"',code)),
  'repair10 release matches gate':snapshot['release']=='0.7.22-alpha.40-phase7.22-multimethod-validation-trace+AT2025+SIA2024+PHASE7.23.12-REPAIR10-DHW-EDITOR-SOURCE-CANDIDATE' and snapshot['release'] in code,
  'historical Stage-E branch still present':old_snapshot['release'] in code and ': latestStageE' in code,
  'source type count remains strictly enforced':'sourceDefinedTypes.Length != declaredSourceTypeCount' in code,
  '133 components still strictly enforced':'componentCount != declaredCount' in code and snapshot['concreteComponentCount']==133,
  'component types unchanged from previous Repair10':len(snapshot['concreteComponentTypes'])==133 and len(set(snapshot['concreteComponentTypes']))==133,
  'source type census provisional retained':snapshot['sourceTypeCount']==1939,
  'Windows-observed raw assembly types documented':snapshot['assemblyTypeCount']==3116,
  'component GUID contract gate retained':'compatibility GUID changed:' in code,
  'PriorityLoad gate retained':'PriorityLoad returned' in code,
}
for label,success in checks.items():
 print(('PASS' if success else 'FAIL')+': '+label)
print(f'Repair10 Repair1 cold-load regression: {sum(checks.values())}/{len(checks)} PASS')
sys.exit(0 if all(checks.values()) else 1)
