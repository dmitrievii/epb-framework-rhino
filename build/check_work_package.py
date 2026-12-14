#!/usr/bin/env python3
"""Prevent accidental cross-worker edits. Master coordinates shared-contract changes."""
import argparse, pathlib, subprocess
ROOT=pathlib.Path(__file__).resolve().parents[1]
O='src/IVANCALC.Eaw.Orchestration/National/'
N='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/'
G='src/IVANCALC.Eaw.Grasshopper/'
P={
 'ventilation':[N+'OENORM_H_5057_1_2025/',O+'H5057/',O+'H5056/H5056H5057PeriodCoupling.cs'],
 'heating':[N+'OENORM_H_5056_1_2025/',O+'H5056/'],
 'cooling':[N+'OENORM_H_5058_1_2025/',O+'H5058/'],
 'model':[G+'Runtime/Ventilation/Ahu/',G+'Runtime/Authoring/Systems/',G+'Runtime/Identity/BuildingEquipmentGraph.cs',G+'Runtime/National/AT/CanonicalH505xNumericalAdapterRuntime.cs',G+'Components/Systems/Ahu/',G+'Components/Systems/ZoneManagerAndAssignmentComponents.cs'],
}
def need(c,m):
 if not c:raise RuntimeError(m)
def check(base,branch,target):
 changed=set(subprocess.check_output(['git','diff','--name-only','--no-renames','-z',base,'HEAD'],cwd=ROOT).decode('utf-8').split('\0'))-{''}
 need(not changed&{'PACKAGE_MANIFEST.json','build/native/source-lock.json'},'Do not commit regenerated distribution locks; CI regenerates them.')
 if target=='main':
  need(branch=='integration/monthly','Only reviewed integration/monthly merges to main.')
 elif target=='integration/monthly':
  stem=branch.split('/');need(len(stem)>=2 and stem[0]=='feature' and stem[1].startswith('monthly-'),'Use assigned feature/monthly-<owner> branch.')
  owner=stem[1][len('monthly-'):];need(owner in {*P,'master'},'Unknown work package: '+owner)
  if owner!='master':
   prefixes=P[owner]+[f'validation/suites/monthly-integration/{owner}/',f'docs/engineering/notes/{owner}/']
   def allowed(n):
    if owner=='heating' and n==O+'H5056/H5056H5057PeriodCoupling.cs':return False
    return any(n.startswith(p) if p.endswith('/') else n==p for p in prefixes)
   bad=sorted(n for n in changed if not allowed(n));need(not bad,'Outside work-package ownership (Master coordination required): '+', '.join(bad[:30]))
   if any(n.startswith('src/') for n in changed):
    need((ROOT/f'validation/suites/monthly-integration/{owner}/suite.json').is_file(),'Source change needs a registered new executable suite for '+owner)
 print('PASS_WORK_PACKAGE_SCOPE',branch,'->',target,'changed',len(changed))
if __name__=='__main__':
 p=argparse.ArgumentParser();p.add_argument('--base',required=True);p.add_argument('--branch',required=True);p.add_argument('--target',required=True);a=p.parse_args();check(a.base,a.branch,a.target)
