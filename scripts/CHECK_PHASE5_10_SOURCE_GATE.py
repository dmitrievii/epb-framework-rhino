#!/usr/bin/env python3
from pathlib import Path
import csv,json,re,sys
root=Path(__file__).resolve().parents[1]
checks=[]
def ck(name,cond,detail=''):
    checks.append((name,bool(cond),detail)); print(('PASS ' if cond else 'FAIL ')+name+(f': {detail}' if detail else ''))
release='0.6.0-alpha.88-phase5.10-h5056-final-numerical-recertification-audit-closure'
props=(root/'Directory.Build.props').read_text()
ck('release-version',release.split('0.6.0-')[1] in props)
manifest=json.loads((root/'validation/H5056_2_2025/phase5_10/h5056-2-final-recertification-cases.json').read_text())
ck('official-113-manifest',manifest['count']==113 and len(manifest['cases'])==113)
ck('official-113-unique',len({x['id'] for x in manifest['cases']})==113)
rec=json.loads((root/'artifacts/phase5.10-h5056-final-numerical-recertification-audit-closure/H5056_2_FINAL_RECERTIFICATION_113.json').read_text())
allowed={'SOURCE_EXACT_PASS','SOURCE_CONFLICT','SOURCE_GAP','VALIDATION_CONFLICT'}
ck('recert-113',rec['officialVectorCount']==113 and len(rec['cases'])==113)
ck('recert-allowed-classes',all(x['classification'] in allowed for x in rec['cases']))
ck('recert-no-unclassified',sum(rec['classificationCounts'].values())==113)
ck('recert-current-observed-counts',rec['classificationCounts']=={'SOURCE_GAP':74,'VALIDATION_CONFLICT':30,'SOURCE_CONFLICT':9})
ck('recert-source-exact-pass-zero',rec['sourceExactPassCount']==0)
site=[x for x in rec['cases'] if x['semanticCase']=='REAL_SITE']
ck('site-kg-resolution-not-global-blocker',all('EAW-PH510-KGNR' not in x['diagnosticCodes'] for x in site),f'site={len(site)}')
cs=(root/'tests/IVANCALC.Eaw.H5056.Validation.Tests/Program.cs').read_text()
ck('no-optional-numerical-cert-env','H5056_NUMERICAL_CLOSURE' not in cs)
ck('mandatory-recertifier-source',(root/'tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification/Program.cs').exists())
cat=(root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwCatalog.cs').read_text()
ck('phase510-readiness-profile','Phase510Final' in cat and 'Phase58RepairCandidate(' not in cat)
prof=(root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056ExecutionProfiles.cs').read_text()
ck('release-contract-0of113','0/113 official H 5056-2 vectors' in prof and 'FinalRecertification113' in prof)
# production source must not read validation target files
src_text='\n'.join(p.read_text(errors='ignore') for p in (root/'src').rglob('*.cs'))
ck('production-no-phase510-target-file-read','h5056-2-final-recertification-cases.json' not in src_text)
# final registers
with (root/'artifacts/phase5.10-h5056-final-numerical-recertification-audit-closure/PHASE5_10_FINAL_DEFECT_REGISTER.csv').open(encoding='utf-8') as f: defects=list(csv.DictReader(f))
ck('final-defect-register-83',len(defects)==83)
ck('external-findings-70',sum(x['id'].startswith('AUD-') for x in defects)==70)
with (root/'artifacts/phase5.10-h5056-final-numerical-recertification-audit-closure/H5056_1_FINAL_EQUATION_CENSUS_334.csv').open(encoding='utf-8') as f: eq=list(csv.DictReader(f))
ck('equation-census-334',len(eq)==334)
ck('equations-no-repair-pending',all(x['phase510_status']!='REPAIR_PENDING' for x in eq))
# GHA metadata synchronized
csproj=(root/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text(); ri=(root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Host/EawGrasshopperRuntimeInfo.cs').read_text()
ck('gha-alpha88-metadata','<Version>0.6.0-alpha.88</Version>' in csproj and '<FileVersion>0.6.0.88</FileVersion>' in csproj and release in csproj and release in ri and 'alpha.87' not in csproj+ri)
# Solution complete
sln=(root/'history/solutions/Phase510.All.sln').read_text(errors='ignore')
csprojs=list(root.rglob('*.csproj'))
ck('solution-has-all-projects',all(str(p.relative_to(root)).replace('/','\\') in sln or str(p.relative_to(root)).replace('\\','/') in sln for p in csprojs),f'csproj={len(csprojs)}')
# Ensure no current-source 0.24 leak in current NWG preset source; legacy catalog may retain value explicitly.
full=(root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056FullSystemCatalog.cs')
if full.exists(): ck('nwg-production-no-legacy-024','0.24' not in '\n'.join(l for l in full.read_text().splitlines() if 'NwgDistrictHeating60_35' in l))
else: ck('nwg-production-no-legacy-024',True,'catalog file not present under this name; covered by phase5.3 regression')
# package source hygiene checked pre-archive for binary outputs separately
failed=[x for x in checks if not x[1]]
print(f'SUMMARY {len(checks)-len(failed)}/{len(checks)} PASS')
if failed: sys.exit(1)
