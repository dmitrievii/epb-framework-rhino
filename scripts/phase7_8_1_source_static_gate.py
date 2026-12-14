from __future__ import annotations
from pathlib import Path
import json,re,sys,xml.etree.ElementTree as ET
ROOT=Path(__file__).resolve().parents[1]
errors=[]
def req(c,m):
    if not c: errors.append(m)

def strip_csharp(text:str)->str:
    out=[];i=0;n=len(text);state='code'
    while i<n:
        c=text[i]; nxt=text[i+1] if i+1<n else ''
        if state=='code':
            if c=='/' and nxt=='/':state='line';out.extend('  ');i+=2;continue
            if c=='/' and nxt=='*':state='block';out.extend('  ');i+=2;continue
            if c=='$' and nxt=='"':state='string';out.extend('  ');i+=2;continue
            if c=='@' and nxt=='"':state='verbatim';out.extend('  ');i+=2;continue
            if c=='"':state='string';out.append(' ');i+=1;continue
            if c=="'":state='char';out.append(' ');i+=1;continue
            out.append(c);i+=1;continue
        if state=='line':
            if c=='\n':state='code';out.append('\n')
            else:out.append(' ')
            i+=1;continue
        if state=='block':
            if c=='*' and nxt=='/':state='code';out.extend('  ');i+=2
            else:out.append('\n' if c=='\n' else ' ');i+=1
            continue
        if state=='string':
            if c=='\\':out.extend('  ');i+=2;continue
            if c=='"':state='code'
            out.append(' ');i+=1;continue
        if state=='verbatim':
            if c=='"' and nxt=='"':out.extend('  ');i+=2;continue
            if c=='"':state='code'
            out.append('\n' if c=='\n' else ' ');i+=1;continue
        if state=='char':
            if c=='\\':out.extend('  ');i+=2;continue
            if c=="'":state='code'
            out.append(' ');i+=1;continue
    req(state in ('code','line'),f'csharp-unterminated:{state}')
    return ''.join(out)

def balanced(p:Path):
    clean=strip_csharp(p.read_text(encoding='utf-8',errors='ignore'));st=[];pair={')':'(',']':'[','}':'{'}
    for idx,c in enumerate(clean):
        if c in '([{':st.append((c,idx))
        elif c in ')]}':
            if not st or st[-1][0]!=pair[c]:errors.append(f'csharp-delimiter:{p.relative_to(ROOT)}:{idx}:{c}');return
            st.pop()
    if st:errors.append(f'csharp-unclosed:{p.relative_to(ROOT)}:{st[-1]}')

json_count=0
for p in ROOT.rglob('*.json'):
    try:json.loads(p.read_text(encoding='utf-8'));json_count+=1
    except Exception as e:errors.append(f'json:{p.relative_to(ROOT)}:{e}')
csproj_count=refs=0
for p in ROOT.rglob('*.csproj'):
    try:ET.parse(p);csproj_count+=1
    except Exception as e:errors.append(f'csproj-xml:{p.relative_to(ROOT)}:{e}');continue
    s=p.read_text(encoding='utf-8',errors='ignore')
    for inc in re.findall(r'<ProjectReference\s+Include="([^"]+)"',s):
        refs+=1;t=(p.parent/Path(inc.replace('\\','/'))).resolve();req(t.exists(),f'broken-project-reference:{p.relative_to(ROOT)}->{inc}')

std=ROOT/'src/EPB/Standards/ISO/ISO_13789/IVANCALC.Epb.Iso13789'
required=['IVANCALC.Epb.Iso13789.csproj','Iso13789Standard.cs','Iso13789Contracts.cs','Iso13789Equations.cs','Iso13789Tables.cs','Iso13789Calculator.cs','Iso13789NormativeCoverage.cs','Iso13789Reporting.cs']
for f in required:req((std/f).exists(),f'iso13789-missing:{f}')
changed=list(std.rglob('*.cs'))+[ROOT/'src/EPB/Core/IVANCALC.Epb.Core/Building/EpbHeatTransferContracts.cs',ROOT/'tests/IVANCALC.Epb.Iso13789.Tests/Program.cs',ROOT/'tests/IVANCALC.Epb.Iso52010.Tests/Program.cs']
for p in changed:
    req(p.exists(),f'missing:{p.relative_to(ROOT)}')
    if p.exists():balanced(p)

if (std/'Iso13789NormativeCoverage.cs').exists():
    cov=(std/'Iso13789NormativeCoverage.cs').read_text()
    req('for (var i=1;i<=13;i++)' in cov,'formula1-13-coverage-missing')
    for t in ['EQ-C1','EQ-B6','EXT-ISO6946','EXT-ISO10077','EXT-ISO13370','EXT-ISO14683','EXT-EN16798-7','SRC-001','SRC-002','VAL-001']:
        req(t in cov,f'coverage-token-missing:{t}')
if (std/'Iso13789Standard.cs').exists():
    st=(std/'Iso13789Standard.cs').read_text()
    for t in ['ISO13789-SRC-001','ISO13789-SRC-002','ISO13789-VAL-001','EpbModule.M2Building, 5','EpbModule.M2Building, 6']:
        req(t in st,f'standard-token-missing:{t}')
if (std/'Iso13789Equations.cs').exists():
    eq=(std/'Iso13789Equations.cs').read_text()
    for t in ['Eq1TransmissionHeatTransferCoefficient','Eq3DirectTransmissionHeatTransferCoefficient','Eq10VentilationHeatTransferCoefficientFromCubicMetresPerHour','Eq13EstimatedAirChangeRateFromLeakageArea','C1UnconditionedSpaceTemperature','AnnexB6DefaultThermalBridgeAllowance']:
        req(t in eq,f'equation-token-missing:{t}')
if (std/'Iso13789Calculator.cs').exists():
    calc=(std/'Iso13789Calculator.cs').read_text()
    for t in ['FromIso6946','FromIso10077','GroundCoefficientFromIso13370','GroundMonthlyAdjustmentFactors','CreateM22Handoff','ActualAirflow','GroundFloorExternalWall']:
        req(t in calc,f'calculator-token-missing:{t}')
if (std/'Iso13789Tables.cs').exists():
    tab=(std/'Iso13789Tables.cs').read_text()
    for t in ['1.205','1.008','0.33','1200.0','5.13','4.14','0.1','10.0']:
        req(t in tab,f'table-token-missing:{t}')

core=ROOT/'src/EPB/Core/IVANCALC.Epb.Core/Building/EpbHeatTransferContracts.cs'
if core.exists():
    ct=core.read_text();req('EpbAirflowQuantityKind' in ct and 'ActualAirflow' in ct and 'DesignRequirement' in ct,'airflow-semantics-contract-missing')

cat=json.loads((ROOT/'src/EPB/Standards/epb-standard-catalogue.json').read_text())
e=next((x for x in cat['standards'] if x.get('id')=='EN_ISO_13789'),None)
req(e is not None,'catalogue-iso13789-missing')
if e:
    req(e.get('modules')==['M2-5','M2-6'],'catalogue-modules-not-m2-5-m2-6')
    req(e.get('integrationStatus')=='integrated-phase7.8.1','catalogue-status')
road=json.loads((ROOT/'src/EPB/Roadmap/phase7-plus-integration-order.json').read_text())
ri=next((x for x in road['roadmap'] if x.get('standard')=='EN ISO 13789'),None);req(ri is not None and ri.get('status')=='INTEGRATED_PHASE7_8_1','roadmap-iso13789')
nexts=[x for x in road['roadmap'] if x.get('status')=='NEXT'];req(len(nexts)==1 and nexts[0].get('standard')=='EN ISO 52016-1','roadmap-next-not-52016')
props=(ROOT/'Directory.Build.props').read_text();req('<VersionPrefix>0.7.8</VersionPrefix>' in props,'version-prefix');req('alpha.2-phase7.8.1-iso13789-m2-5-m2-6-transmission-aggregation' in props,'version-suffix')
gh=(ROOT/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text();req('IVANCALC.Epb.Iso13789.csproj' in gh,'gh-ref');req('Monolith\\EPB\\ISO13789' in gh,'gh-monolith');req('0.7.8-alpha.2' in gh,'gh-version')

sln=ROOT/'IVANCALC.Eaw.sln';txt=sln.read_text(encoding='utf-8',errors='ignore');rows=re.findall(r'^Project\("\{[^}]+\}"\)\s*=\s*"([^"]+)",\s*"([^"]+)",\s*"\{([^}]+)\}"',txt,re.M);guids=[];sp=0
for name,path,g in rows:
    guids.append(g.upper())
    if path.lower().endswith('.csproj'):
        sp+=1;req((ROOT/Path(path.replace('\\','/'))).exists(),f'solution-project-missing:{name}:{path}')
req(len(guids)==len(set(guids)),'solution-duplicate-guid')
for name in ['IVANCALC.Epb.Iso13789','IVANCALC.Epb.Iso13789.Tests']:req(any(r[0]==name for r in rows),f'solution-missing:{name}')

for p in ROOT.rglob('*'):
    if not p.is_file():continue
    rel=p.relative_to(ROOT);low=p.name.lower()
    if low.endswith('.pdf'):errors.append(f'pdf-in-source:{rel}')
    if low.endswith(('.dll','.exe','.pdb','.so','.dylib')):errors.append(f'compiled-binary-in-source:{rel}')
    if any(part in ('bin','obj','__pycache__','.pytest_cache') for part in rel.parts):errors.append(f'build-cache-in-source:{rel}')

if errors:
    print(f'FAIL phase7.8.1 source static gate: {len(errors)} issue(s)')
    for e in errors[:300]:print(' -',e)
    sys.exit(1)
print(f'PASS phase7.8.1 source static gate | JSON={json_count} | csproj={csproj_count} | ProjectReferences={refs} | solutionProjects={sp} | changedCSharp={len(changed)}')
