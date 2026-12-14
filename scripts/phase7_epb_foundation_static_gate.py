from pathlib import Path
import hashlib, json, re, sys
ROOT=Path(__file__).resolve().parents[1]
fail=[]

def req(c,m):
    if not c: fail.append(m)

# Generic core must remain country-neutral.
core=ROOT/'src/EPB/Core/IVANCALC.Epb.Core'
text='\n'.join(p.read_text(encoding='utf-8',errors='ignore') for p in core.rglob('*.cs'))
for forbidden in ['IVANCALC.Eaw.', 'B8110', 'H5050', 'H5056', 'H5057', 'H5058', 'H5059', 'OibRl6']:
    req(forbidden not in text, f'generic-core-leak:{forbidden}')

# Required topology.
for rel in [
 'src/EPB/Core/IVANCALC.Epb.Core/IVANCALC.Epb.Core.csproj',
 'src/EPB/Modules/epb-modules.json',
 'src/EPB/Standards/epb-standard-catalogue.json',
 'src/EPB/Profiles/AT2025/profile.json',
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_5_2025',
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025',
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025',
 'src/IVANCALC.Eaw.Normative.At2025/Regulations/AT/OIB_RL6_2025',
]: req((ROOT/rel).exists(), f'missing:{rel}')
for legacy in ['Profile','B8110_6_1','H5050_1','H5056_1','H5057_1','H5058_1','H5059_1','OibRl6_2025','Climate','UsageProfiles']:
    req(not (ROOT/'src/IVANCALC.Eaw.Normative.At2025'/legacy).exists(), f'legacy-folder-still-present:{legacy}')

# AT profile must remain monthly only.
profile=json.loads((ROOT/'src/EPB/Profiles/AT2025/profile.json').read_text(encoding='utf-8'))
req(profile.get('supportedTimeBases') == ['Monthly'], 'AT2025-time-basis-not-monthly-only')
req('hourly' in profile.get('explicitNonGoal','').lower() and 'does not replace' in profile.get('explicitNonGoal','').lower(), 'hourly-nongoal-missing')

# Catalogue coverage and current cumulative roadmap state.
cat=json.loads((ROOT/'src/EPB/Standards/epb-standard-catalogue.json').read_text(encoding='utf-8'))
ids={s['id'] for s in cat['standards']}
for needed in ['EN_ISO_6946','EN_ISO_10077_1','EN_ISO_13370','EN_ISO_14683','EN_ISO_13786','EN_ISO_52022_1','EN_ISO_52022_3','EN_ISO_52010_1','EN_16798_1','EN_ISO_52016_1','EN_ISO_52017_1','EN_ISO_52016_3','ISO_13790_2008']:
    req(needed in ids, f'catalogue-missing:{needed}')
status={s['id']:s.get('integrationStatus','') for s in cat['standards']}
req(status.get('EN_ISO_6946','').startswith('integrated'), 'iso6946-not-integrated')
req(status.get('EN_ISO_10077_1','').startswith('integrated'), 'iso10077-1-not-integrated')
req(status.get('EN_ISO_13370','').startswith('integrated'), 'iso13370-not-integrated')
req(status.get('EN_ISO_14683','').startswith('integrated'), 'iso14683-not-integrated')
req(status.get('EN_ISO_13786','').startswith('integrated'), 'iso13786-not-integrated')
req(status.get('EN_ISO_52022_1','').startswith('integrated'), 'iso52022-1-not-integrated')
req(status.get('EN_ISO_52022_3','').startswith('integrated'), 'iso52022-3-not-integrated')
req(status.get('EN_ISO_52010_1','').startswith('integrated'), 'iso52010-1-not-integrated')
req(status.get('EN_16798_1','').startswith('integrated'), 'en16798-1-not-integrated')
req(status.get('EN_ISO_52016_1','').startswith('integrated'), 'iso52016-1-not-integrated')
req(status.get('EN_ISO_52017_1','').startswith('integrated'), 'iso52017-1-not-integrated')
req(status.get('EN_ISO_52016_3','').startswith('integrated'), 'iso52016-3-not-integrated')
req(status.get('ISO_13790_2008','').startswith('integrated'), 'iso13790-not-integrated')
iso13790=next((x for x in cat['standards'] if x['id']=='ISO_13790_2008'),{})
req(iso13790.get('primaryPdfReconciled') is True,'iso13790-primary-pdf-not-reconciled')
req(iso13790.get('primarySourceGate')=='PASS_WITH_CLASSIFIED_SOURCE_ISSUE_ISO13790_SRC_001','iso13790-source-issue-gate')
road=json.loads((ROOT/'src/EPB/Roadmap/phase7-plus-integration-order.json').read_text(encoding='utf-8'))
nexts=[x for x in road['roadmap'] if x.get('status')=='NEXT']
req(len(nexts)==0,'unexpected-phase7-next-target')
legacy=next((x for x in road['roadmap'] if x.get('standard')=='ISO 13790:2008'),{})
req(legacy.get('status')=='INTEGRATED_PHASE7_15_PRIMARY_PDF_RECONCILED','roadmap-iso13790-status')

# ProjectReference targets resolve.
for proj in ROOT.rglob('*.csproj'):
    s=proj.read_text(encoding='utf-8',errors='ignore')
    for inc in re.findall(r'<ProjectReference\s+Include="([^"]+)"',s):
        target=(proj.parent/Path(inc.replace('\\','/'))).resolve()
        req(target.exists(), f'broken-project-reference:{proj.relative_to(ROOT)}->{inc}')

if fail:
    print(f'FAIL {len(fail)}')
    for x in fail: print(x)
    sys.exit(1)
print('PASS phase7 EPB foundation static gate')
