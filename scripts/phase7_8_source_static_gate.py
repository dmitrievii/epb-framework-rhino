from __future__ import annotations
from pathlib import Path
import json, re, sys
import xml.etree.ElementTree as ET

ROOT=Path(__file__).resolve().parents[1]
errors=[]
def req(c,m):
    if not c: errors.append(m)

def strip_csharp(text:str)->str:
    out=[]; i=0; n=len(text); state='code'
    while i<n:
        c=text[i]; nxt=text[i+1] if i+1<n else ''
        if state=='code':
            if c=='/' and nxt=='/': state='line'; out.extend('  '); i+=2; continue
            if c=='/' and nxt=='*': state='block'; out.extend('  '); i+=2; continue
            if c=='$' and nxt=='"': state='string'; out.extend('  '); i+=2; continue
            if c=='@' and nxt=='"': state='verbatim'; out.extend('  '); i+=2; continue
            if c=='$' and nxt=='@' and i+2<n and text[i+2]=='"': state='verbatim'; out.extend('   '); i+=3; continue
            if c=='@' and nxt=='$' and i+2<n and text[i+2]=='"': state='verbatim'; out.extend('   '); i+=3; continue
            if c=='"': state='string'; out.append(' '); i+=1; continue
            if c=="'": state='char'; out.append(' '); i+=1; continue
            out.append(c); i+=1; continue
        if state=='line':
            if c=='\n': state='code'; out.append('\n')
            else: out.append(' ')
            i+=1; continue
        if state=='block':
            if c=='*' and nxt=='/': state='code'; out.extend('  '); i+=2
            else: out.append('\n' if c=='\n' else ' '); i+=1
            continue
        if state=='string':
            if c=='\\': out.extend('  '); i+=2; continue
            if c=='"': state='code'
            out.append(' '); i+=1; continue
        if state=='verbatim':
            if c=='"' and nxt=='"': out.extend('  '); i+=2; continue
            if c=='"': state='code'
            out.append('\n' if c=='\n' else ' '); i+=1; continue
        if state=='char':
            if c=='\\': out.extend('  '); i+=2; continue
            if c=="'": state='code'
            out.append(' '); i+=1; continue
    req(state in ('code','line'),f'csharp-unterminated:{state}')
    return ''.join(out)

def balanced(p:Path):
    clean=strip_csharp(p.read_text(encoding='utf-8',errors='ignore')); st=[]; pair={')':'(',']':'[','}':'{'}
    for idx,c in enumerate(clean):
        if c in '([{': st.append((c,idx))
        elif c in ')]}':
            if not st or st[-1][0]!=pair[c]: errors.append(f'csharp-delimiter:{p.relative_to(ROOT)}:{idx}:{c}'); return
            st.pop()
    if st: errors.append(f'csharp-unclosed:{p.relative_to(ROOT)}:{st[-1]}')

json_count=0
for p in ROOT.rglob('*.json'):
    try: json.loads(p.read_text(encoding='utf-8')); json_count+=1
    except Exception as e: errors.append(f'json:{p.relative_to(ROOT)}:{e}')

csproj_count=refs=0
for p in ROOT.rglob('*.csproj'):
    try: ET.parse(p); csproj_count+=1
    except Exception as e: errors.append(f'csproj-xml:{p.relative_to(ROOT)}:{e}'); continue
    s=p.read_text(encoding='utf-8',errors='ignore')
    for inc in re.findall(r'<ProjectReference\s+Include="([^"]+)"',s):
        refs+=1; t=(p.parent/Path(inc.replace('\\','/'))).resolve(); req(t.exists(),f'broken-project-reference:{p.relative_to(ROOT)}->{inc}')

changed=list((ROOT/'src/EPB/Standards/CEN/EN_16798_1').rglob('*.cs'))+[
 ROOT/'src/EPB/Core/IVANCALC.Epb.Core/Occupancy/EpbIndoorEnvironmentContracts.cs',
 ROOT/'src/EPB/Core/IVANCALC.Epb.Core/Provenance/EpbSourceReference.cs',
 ROOT/'src/IVANCALC.Eaw.Grasshopper/Components/Building/OccupancyProfileComponent.cs',
 ROOT/'src/IVANCALC.Eaw.Grasshopper/Components/Building/IndoorConditionsComponent.cs',
 ROOT/'tests/IVANCALC.Epb.En16798.Tests/Program.cs',
 ROOT/'tests/IVANCALC.Eaw.Grasshopper.Phase78.IndoorConditions.Tests/Program.cs']
for p in changed:
    req(p.exists(),f'missing-phase78-csharp:{p.relative_to(ROOT)}')
    if p.exists(): balanced(p)

std=ROOT/'src/EPB/Standards/CEN/EN_16798_1/IVANCALC.Epb.En16798'
for f in ['IVANCALC.Epb.En16798.csproj','En16798Standard.cs','En16798Equations.cs','En16798Tables.cs','En16798Schedules.cs','En16798Calculator.cs','En16798NormativeCoverage.cs','En16798Reporting.cs']:
    req((std/f).exists(),f'en16798-missing:{f}')

cov=(std/'En16798NormativeCoverage.cs').read_text() if (std/'En16798NormativeCoverage.cs').exists() else ''
req('for (var i = 1; i <= 22; i++)' in cov,'annex-a-22-template-surfaces-missing')
req('for (var i = 1; i <= 21; i++)' in cov,'annex-b-21-table-surfaces-missing')
req('for (var i = 1; i <= 10; i++)' in cov,'annex-c-10-profiles-missing')
req('EXT-EN16798-7' in cov and 'Actual natural ventilation airflow remains external' in cov,'actual-airflow-boundary-missing')
req('EXT-ISO7730' in cov and 'PMV/PPD formula body remains owned by EN ISO 7730' in cov,'iso7730-boundary-missing')
req('EN16798-SRC-001' in (std/'En16798Standard.cs').read_text(),'source-issue-missing')

eq=(std/'En16798Equations.cs').read_text() if (std/'En16798Equations.cs').exists() else ''
for token in ['Formula (1)','Formula (2)','Formula (B.1)','Formula (B.2)','Formula (B.3)','runningMeanOutdoorTemperatureC > 10d && runningMeanOutdoorTemperatureC < 30d']:
    req(token in eq,f'equation-token-missing:{token}')

tab=(std/'En16798Tables.cs').read_text() if (std/'En16798Tables.cs').exists() else ''
for token in ['15.0d, 10.0d','0.35d, 0.7d, 1.4d','MinimumOccupiedOutdoorAirflowLpsPerson','60.0d, 25.0d, 12.0d']:
    if token=='MinimumOccupiedOutdoorAirflowLpsPerson':
        req(token in (std/'En16798Calculator.cs').read_text(),f'token-missing:{token}')
    else: req(token in tab,f'table-token-missing:{token}')

sched=(std/'En16798Schedules.cs').read_text() if (std/'En16798Schedules.cs').exists() else ''
for pid in ['school_classroom','day_care_kindergarten','department_store','meeting_room','office_landscaped','office_single','restaurant','residential_apartment_retired','residential_apartment','residential_detached_house']:
    req(f'd["{pid}"]' in sched,f'annex-c-profile-missing:{pid}')
req('null, // lighting_gain_w_m2' in sched,'missing-lighting-not-preserved')

# Catalogue/roadmap semantics.
cat=json.loads((ROOT/'src/EPB/Standards/epb-standard-catalogue.json').read_text())
e=next((x for x in cat['standards'] if x.get('id')=='EN_16798_1'),None)
req(e is not None,'catalogue-en16798-missing')
if e:
    req(e.get('modules')==['M1-6'],'catalogue-en16798-owner-not-m1-6')
    req(str(e.get('integrationStatus','')).startswith('integrated'),'catalogue-en16798-not-integrated')
road=json.loads((ROOT/'src/EPB/Roadmap/phase7-plus-integration-order.json').read_text())
nexts=[x for x in road['roadmap'] if x.get('status')=='NEXT']
req(len(nexts)==1 and nexts[0].get('standard')=='EN ISO 52016-1','roadmap-next-not-iso52016')
req(any(x.get('status')=='INTEGRATED_PHASE7_8' for x in road['roadmap']),'roadmap-phase78-not-integrated')
req(road.get('relatedFutureStandards',[{}])[0].get('standard')=='ISO 17772-1','iso17772-separate-plan-missing')

# Solution integrity.
sln=ROOT/'IVANCALC.Eaw.sln'; txt=sln.read_text(encoding='utf-8',errors='ignore')
rows=re.findall(r'^Project\("\{[^}]+\}"\)\s*=\s*"([^"]+)",\s*"([^"]+)",\s*"\{([^}]+)\}"',txt,re.M)
guids=[]; sln_projects=0
for name,path,g in rows:
    guids.append(g.upper())
    if path.lower().endswith('.csproj'):
        sln_projects+=1; req((ROOT/Path(path.replace('\\','/'))).exists(),f'solution-project-missing:{name}:{path}')
req(len(guids)==len(set(guids)),'solution-duplicate-project-guid')
for name in ['IVANCALC.Epb.En16798','IVANCALC.Epb.En16798.Tests','IVANCALC.Eaw.Grasshopper.Phase78.IndoorConditions.Tests']:
    req(any(r[0]==name for r in rows),f'solution-phase78-project-missing:{name}')

# Version / GH wiring.
props=(ROOT/'Directory.Build.props').read_text(); gh=(ROOT/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text()
req('<VersionPrefix>0.7.8</VersionPrefix>' in props,'version-prefix-not-0.7.8')
req('phase7.8-en16798-m1-6-indoor-conditions' in props,'version-suffix-not-phase78')
req('IVANCALC.Epb.En16798.csproj' in gh,'gh-en16798-projectref-missing')
req('Monolith\\EPB\\EN16798' in gh,'gh-monolith-en16798-compile-missing')
req('0.7.8-alpha.1' in gh,'gh-version-not-phase78')

# Source tree cleanliness.
for p in ROOT.rglob('*'):
    if not p.is_file(): continue
    rel=p.relative_to(ROOT); low=p.name.lower()
    if low.endswith('.pdf'): errors.append(f'pdf-in-source:{rel}')
    if low.endswith(('.dll','.exe','.pdb','.so','.dylib')): errors.append(f'compiled-binary-in-source:{rel}')
    if any(part in ('bin','obj','__pycache__','.pytest_cache') for part in rel.parts): errors.append(f'build-cache-in-source:{rel}')

if errors:
    print(f'FAIL phase7.8 source static gate: {len(errors)} issue(s)')
    for e in errors[:300]: print(' -',e)
    sys.exit(1)
print(f'PASS phase7.8 source static gate | JSON={json_count} | csproj={csproj_count} | ProjectReferences={refs} | solutionProjects={sln_projects} | changedCSharp={len(changed)}')
