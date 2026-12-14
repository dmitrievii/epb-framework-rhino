from __future__ import annotations
from pathlib import Path
import json, re, sys
import xml.etree.ElementTree as ET

ROOT=Path(__file__).resolve().parents[1]
errors=[]
def req(c,m):
    if not c: errors.append(m)

def strip_csharp_literals_and_comments(text:str)->str:
    out=[]; i=0; n=len(text); state='code'
    while i<n:
        c=text[i]; nxt=text[i+1] if i+1<n else ''
        if state=='code':
            if c=='/' and nxt=='/': state='line'; out.extend('  '); i+=2; continue
            if c=='/' and nxt=='*': state='block'; out.extend('  '); i+=2; continue
            # regular/interpolated string: $"...", string: "..."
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
    req(state in ('code','line'), f'csharp-unterminated-lexical-state:{state}')
    return ''.join(out)

def balanced(text:str, rel:str):
    clean=strip_csharp_literals_and_comments(text)
    pairs={')':'(',']':'[','}':'{'}; stack=[]
    for idx,c in enumerate(clean):
        if c in '([{': stack.append((c,idx))
        elif c in ')]}':
            if not stack or stack[-1][0]!=pairs[c]:
                errors.append(f'csharp-delimiter:{rel}:{idx}:{c}'); return
            stack.pop()
    if stack: errors.append(f'csharp-unclosed:{rel}:{stack[-1][0]}@{stack[-1][1]}')

# Parse all JSON.
json_count=0
for p in ROOT.rglob('*.json'):
    try: json.loads(p.read_text(encoding='utf-8')); json_count+=1
    except Exception as e: errors.append(f'json:{p.relative_to(ROOT)}:{e}')

# Parse every csproj as XML and resolve ProjectReference edges.
csproj_count=0; refs=0
for p in ROOT.rglob('*.csproj'):
    try: ET.parse(p); csproj_count+=1
    except Exception as e: errors.append(f'csproj-xml:{p.relative_to(ROOT)}:{e}'); continue
    s=p.read_text(encoding='utf-8',errors='ignore')
    for inc in re.findall(r'<ProjectReference\s+Include="([^"]+)"',s):
        refs+=1; t=(p.parent/Path(inc.replace('\\','/'))).resolve()
        req(t.exists(), f'broken-project-reference:{p.relative_to(ROOT)}->{inc}')

# Lightweight lexical delimiter check for Phase 7.7 changed/new C# source.
# Historical files contain C# lexical constructs that this intentionally small checker does not parse.
phase77_cs = list((ROOT/'src/EPB/Standards/ISO/ISO_52010_1').rglob('*.cs')) + [
    ROOT/'src/EPB/Core/IVANCALC.Epb.Core/Climate/EpbClimateContracts.cs',
    ROOT/'src/IVANCALC.Eaw.Grasshopper/Components/Building/WeatherDataComponent.cs',
    ROOT/'src/IVANCALC.Eaw.Grasshopper/Components/Building/ExternalClimateComponent.cs',
    ROOT/'tests/IVANCALC.Epb.Iso52010.Tests/Program.cs',
    ROOT/'tests/IVANCALC.Eaw.Grasshopper.Phase77.ExternalClimate.Tests/Program.cs',
]
cs_count=0
for p in phase77_cs:
    req(p.exists(),f'phase77-csharp-missing:{p.relative_to(ROOT)}')
    if p.exists():
        cs_count+=1; balanced(p.read_text(encoding='utf-8',errors='ignore'),str(p.relative_to(ROOT)))

# Solution project paths / GUID uniqueness.
sln=ROOT/'IVANCALC.Eaw.sln'
req(sln.exists(),'solution-missing')
if sln.exists():
    txt=sln.read_text(encoding='utf-8',errors='ignore')
    rows=re.findall(r'^Project\("\{[^}]+\}"\)\s*=\s*"([^"]+)",\s*"([^"]+)",\s*"\{([^}]+)\}"',txt,re.M)
    guids=[]; csproj_rows=0
    for name,path,guid in rows:
        guids.append(guid.upper())
        if path.lower().endswith('.csproj'):
            csproj_rows+=1
            req((ROOT/Path(path.replace('\\','/'))).exists(),f'solution-project-missing:{name}:{path}')
    req(len(guids)==len(set(guids)),'solution-duplicate-project-guid')

# Phase 7.7 hard requirements.
std=ROOT/'src/EPB/Standards/ISO/ISO_52010_1/IVANCALC.Epb.Iso52010'
for f in ['IVANCALC.Epb.Iso52010.csproj','Iso52010Equations.cs','Iso52010Calculator.cs','Iso52010EpwProvider.cs','Iso52010NormativeCoverage.cs']:
    req((std/f).exists(),f'iso52010-missing:{f}')
eq=(std/'Iso52010Equations.cs').read_text(encoding='utf-8') if (std/'Iso52010Equations.cs').exists() else ''
# Individual formula markers may be grouped in comments (e.g. Formulae (3) to (7)); the coverage register is the exhaustive 1..43 machine census.
req('Formula (1)' in eq and 'Formula (43)' in eq,'iso52010-equation-endpoints-missing')
tab=(std/'Iso52010Tables.cs').read_text(encoding='utf-8') if (std/'Iso52010Tables.cs').exists() else ''
req('PerezClearnessKRadNeg3 = 1.014' in tab,'normative-perez-K-not-1.014')
req('DemoSpreadsheetPerezKRadNeg3 = 1.104' in tab,'demo-perez-K-compatibility-not-isolated')
req('SolarConstantWm2 = 1370.0' in tab,'solar-constant-not-1370')
req('GlobalLuminousEfficacyLmW = 115.0' in tab,'luminous-efficacy-not-115')
coverage=(std/'Iso52010NormativeCoverage.cs').read_text(encoding='utf-8') if (std/'Iso52010NormativeCoverage.cs').exists() else ''
req('for (var i = 1; i <= 43; i++)' in coverage,'coverage-not-43-equations')

for rel in [
 'tests/IVANCALC.Epb.Iso52010.Tests/IVANCALC.Epb.Iso52010.Tests.csproj',
 'tests/IVANCALC.Eaw.Grasshopper.Phase77.ExternalClimate.Tests/IVANCALC.Eaw.Grasshopper.Phase77.ExternalClimate.Tests.csproj',
 'src/IVANCALC.Eaw.Grasshopper/Components/Building/WeatherDataComponent.cs',
 'src/IVANCALC.Eaw.Grasshopper/Components/Building/ExternalClimateComponent.cs',
 'scripts/PHASE7_7_GATE_LINUX.sh','scripts/PHASE7_7_GATE.cmd']:
    req((ROOT/rel).exists(),f'phase77-missing:{rel}')

# Ensure no licensed standards / compiled output are accidentally present in source tree.
for p in ROOT.rglob('*'):
    if not p.is_file(): continue
    rel=p.relative_to(ROOT)
    low=p.name.lower()
    if low.endswith('.pdf'): errors.append(f'licensed-or-pdf-in-source:{rel}')
    if low.endswith(('.dll','.exe','.pdb','.so','.dylib')): errors.append(f'compiled-binary-in-source:{rel}')
    if any(part in ('bin','obj','__pycache__','.pytest_cache') for part in rel.parts): errors.append(f'build-cache-in-source:{rel}')

if errors:
    print(f'FAIL phase7.7 source static gate: {len(errors)} issue(s)')
    for e in errors[:200]: print(' -',e)
    sys.exit(1)
print(f'PASS phase7.7 source static gate | JSON={json_count} | csproj={csproj_count} | ProjectReferences={refs} | C#={cs_count}')
