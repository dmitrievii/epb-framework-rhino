from __future__ import annotations
from pathlib import Path
import csv, hashlib, json, re, sys, xml.etree.ElementTree as ET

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

# Parse machine-readable source surfaces and project graph.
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

std=ROOT/'src/EPB/Standards/ISO/ISO_52016_1/IVANCALC.Epb.Iso52016'
required=['IVANCALC.Epb.Iso52016.csproj','Iso52016Standard.cs','Iso52016Contracts.cs','Iso52016HourlyNodeProperties.cs','Iso52016HourlySolver.cs','Iso52016MonthlyBalanceKernel.cs','Iso52016Monthly.cs','Iso52016NormativeCoverage.cs','Iso52016PreprocessorAdapters.cs']
for f in required:req((std/f).exists(),f'iso52016-missing:{f}')
changed=list(std.rglob('*.cs'))+[ROOT/'tests/IVANCALC.Epb.Iso52016.Tests/Program.cs']
for p in changed:
    req(p.exists(),f'missing:{p.relative_to(ROOT)}')
    if p.exists():balanced(p)

# Frozen source package provenance and exact audit census.
frozen=ROOT/'src/EPB/Standards/ISO/ISO_52016_1/python_reference/standard_package'
provp=ROOT/'src/EPB/Standards/ISO/ISO_52016_1/FROZEN_SOURCE_PROVENANCE.json'
req(frozen.exists(),'frozen-package-missing'); req(provp.exists(),'frozen-provenance-missing')
if provp.exists():
    prov=json.loads(provp.read_text())
    req(prov.get('sourceArchiveSha256')=='61def1d24212b6ffa632364c787a7983d4ad6b535887a871daa61128ed2c367e','frozen-archive-sha')
    req(prov.get('sourcePackageVersion')=='v0.96_monthly_preprocessor_orchestrator_and_contract_to_helper_binding','frozen-version')
    req(prov.get('copiedFileCount')==471,'frozen-file-count')
    req(prov.get('copiedTreeSha256')=='0b3435c8ad746613e94a257d0b1a4f3b394eac960e7bf60e8c6ffc1008078cc8','frozen-tree-hash')
if frozen.exists():
    eqp=frozen/'audit_inventory/equation_inventory.csv'; tap=frozen/'audit_inventory/table_inventory.csv'
    with eqp.open(encoding='utf-8-sig',newline='') as f:eq=list(csv.DictReader(f))
    with tap.open(encoding='utf-8-sig',newline='') as f:tab=list(csv.DictReader(f))
    req(len(eq)==608,'equation-inventory-count')
    status={}
    for r in eq:status[r['implementation_status']]=status.get(r['implementation_status'],0)+1
    req(status=={'implemented':598,'implemented_as_data':5,'external_reference_required':5},f'equation-status-census:{status}')
    req(len(tab)==151,'table-inventory-count')
    ts={}
    for r in tab:ts[r['implementation_status']]=ts.get(r['implementation_status'],0)+1
    req(ts=={'implemented_as_data':138,'implemented_as_validation_reference':13},f'table-status-census:{ts}')

# C# coverage, validation claims, adapters and primary-source ground contract hardening.
if (std/'Iso52016NormativeCoverage.cs').exists():
    cov=(std/'Iso52016NormativeCoverage.cs').read_text()
    for t in ['608','598','151','138','13','Best600CachedXlsmHourlyEquivalence','Best940CachedXlsmMonthlyEquivalence','FinalMultiCaseClause72Validation']:
        req(t in cov,f'coverage-token-missing:{t}')
if (std/'Iso52016Standard.cs').exists():
    st=(std/'Iso52016Standard.cs').read_text()
    for t in ['EN_ISO_52016_1','v0.96_monthly_preprocessor_orchestrator_and_contract_to_helper_binding','61def1d24212b6ffa632364c787a7983d4ad6b535887a871daa61128ed2c367e','EpbModule.M2Building, 2','EpbModule.M2Building, 3','EpbModule.M2Building, 6','EpbModule.M3Heating, 3','EpbModule.M4Cooling, 3','EpbModule.M6Humidification, 3','EpbModule.M7Dehumidification, 3']:
        req(t in st,f'standard-token-missing:{t}')
if (std/'Iso52016HourlySolver.cs').exists():
    hs=(std/'Iso52016HourlySolver.cs').read_text()
    for t in ['SolveLinearSystem','InitialStateTemperatureCelsius','HeatingEmissionConvectiveFraction','CoolingEmissionConvectiveFraction','VirtualGroundTemperaturesCelsiusByMonth','MonthIndexOneBased','cached-XLSM equivalence']:
        req(t in hs,f'hourly-token-missing:{t}')
if (std/'Iso52016Monthly.cs').exists():
    mo=(std/'Iso52016Monthly.cs').read_text()
    for t in ['HeatingNeedKilowattHours','CoolingNeedKilowattHours','HasLongUnoccupiedPeriod','NotSupportedException']:
        req(t in mo,f'monthly-token-missing:{t}')
    req('Iso52016MonthlyBalanceKernel.CalculateCoolingUnadjusted' in mo,'monthly-shared-kernel-route')
if (std/'Iso52016MonthlyBalanceKernel.cs').exists():
    mk=(std/'Iso52016MonthlyBalanceKernel.cs').read_text()
    req('heatGainsKilowattHours - eta * heatTransferKilowattHours' in mk,'monthly-eq101-cooling-sign')
    req('HeatingGainUtilization' in mk and 'CoolingHeatTransferUtilization' in mk,'monthly-utilization-core')
    req('f_corr' not in strip_csharp(mk),'iso-core-must-not-own-national-fcorr')
    req('IntermittentCoolingReductionFactor' not in mk,'iso-core-must-not-own-facade-intermittency-factor')
if (std/'Iso52016PreprocessorAdapters.cs').exists():
    ad=(std/'Iso52016PreprocessorAdapters.cs').read_text()
    for t in ['FromIso13789M22Handoff','StrictGroundFromIso13370','FromEn16798Profile','FromIso52010AndUseProfile','ConstantActualVentilationFromIso13789','VirtualGroundTemperaturesCelsius','0.5/groundProperties.ThermalConductivityWattsPerMetreKelvin']:
        req(t in ad,f'adapter-token-missing:{t}')
    req('ventilation requirement intentionally not mapped' in ad,'design-airflow-guard-missing')

# Monthly-method consolidation: B 8110 reuses the ISO parent-method kernel while retaining national f_corr.
atproj=ROOT/'src/IVANCALC.Eaw.Normative.At2025/IVANCALC.Eaw.Normative.At2025.csproj'
atcalc=ROOT/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Demand/B8110MonthlyDemandCalculator.cs'
if atproj.exists(): req('IVANCALC.Epb.Iso52016.csproj' in atproj.read_text(),'at2025-missing-iso52016-project-reference')
if atcalc.exists():
    at=atcalc.read_text()
    req('Iso52016MonthlyBalanceKernel.CalculateHeating' in at,'b8110-heating-not-shared')
    req('Iso52016MonthlyBalanceKernel.CalculateCoolingUnadjusted' in at,'b8110-cooling-not-shared')
    req('CoolingCorrection' in at and '1.4' in at and '130.0' in at,'b8110-national-fcorr-missing')
    req('CoolingDemandBalancePolicy.Iso52016Reconciled' in at,'b8110-reconciled-production-policy-missing')

# Catalogue, roadmap, versioning and GHA source inclusion.
cat=json.loads((ROOT/'src/EPB/Standards/epb-standard-catalogue.json').read_text())
e=next((x for x in cat['standards'] if x.get('id')=='EN_ISO_52016_1'),None);req(e is not None,'catalogue-iso52016-missing')
if e:
    req(e.get('modules')==['M2-2','M2-3','M2-6','M3-3','M4-3','M6-3','M7-3'],'catalogue-modules')
    req(e.get('integrationStatus')=='integrated-phase7.9','catalogue-status')
road=json.loads((ROOT/'src/EPB/Roadmap/phase7-plus-integration-order.json').read_text())
ri=next((x for x in road['roadmap'] if x.get('standard')=='EN ISO 52016-1'),None);req(ri is not None and ri.get('status')=='INTEGRATED_PHASE7_9','roadmap-iso52016')
nexts=[x for x in road['roadmap'] if x.get('status')=='NEXT'];req(len(nexts)==0,'unexpected-phase7-next-target');r17=next((x for x in road['roadmap'] if x.get('standard')=='EN ISO 52017-1'),None);req(r17 is not None and r17.get('status')=='INTEGRATED_PHASE7_14','roadmap-52017-not-integrated')
props=(ROOT/'Directory.Build.props').read_text();req(re.search(r'<VersionPrefix>0\.7\.\d+</VersionPrefix>', props) is not None,'version-prefix');req('<VersionSuffix>' in props and '</VersionSuffix>' in props,'version-suffix')
gh=(ROOT/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text();req('IVANCALC.Epb.Iso52016.csproj' in gh,'gh-ref');req('Monolith\\EPB\\ISO52016' in gh,'gh-monolith');req('<Version>0.7.' in gh,'gh-version-family')
profile=json.loads((ROOT/'src/EPB/Profiles/AT2025/profile.json').read_text());req(profile.get('supportedTimeBases')==['Monthly'],'at2025-timebase-must-remain-monthly')

# Solution graph.
sln=ROOT/'IVANCALC.Eaw.sln';txt=sln.read_text(encoding='utf-8',errors='ignore');rows=re.findall(r'^Project\("\{[^}]+\}"\)\s*=\s*"([^"]+)",\s*"([^"]+)",\s*"\{([^}]+)\}"',txt,re.M);guids=[];sp=0
for name,path,g in rows:
    guids.append(g.upper())
    if path.lower().endswith('.csproj'):
        sp+=1;req((ROOT/Path(path.replace('\\','/'))).exists(),f'solution-project-missing:{name}:{path}')
req(len(guids)==len(set(guids)),'solution-duplicate-guid')
for name in ['IVANCALC.Epb.Iso52016','IVANCALC.Epb.Iso52016.Tests']:req(any(r[0]==name for r in rows),f'solution-missing:{name}')

# Clean source package policy.
for p in ROOT.rglob('*'):
    if not p.is_file():continue
    rel=p.relative_to(ROOT);low=p.name.lower()
    if low.endswith('.pdf'):errors.append(f'pdf-in-source:{rel}')
    if low.endswith(('.dll','.exe','.pdb','.so','.dylib')):errors.append(f'compiled-binary-in-source:{rel}')
    if any(part in ('bin','obj','__pycache__','.pytest_cache') for part in rel.parts):errors.append(f'build-cache-in-source:{rel}')

if errors:
    print(f'FAIL phase7.9 ISO 52016 source static gate: {len(errors)} issue(s)')
    for e in errors[:300]:print(' -',e)
    sys.exit(1)
print(f'PASS phase7.9 ISO 52016 source static gate | JSON={json_count} | csproj={csproj_count} | ProjectReferences={refs} | solutionProjects={sp} | ISO52016CSharp={len(changed)} | frozenEquations={len(eq)} | frozenTables={len(tab)}')
