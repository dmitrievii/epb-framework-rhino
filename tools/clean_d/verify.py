#!/usr/bin/env python3
import pathlib,json,hashlib,re,collections
R=pathlib.Path(__file__).resolve().parents[2];A=R/'audit/clean_d';G=R/'src/IVANCALC.Eaw.Grasshopper';m=json.loads((A/'migration.json').read_text());sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
def need(c,msg):
 if not c:raise RuntimeError(msg)
reg=G/'Runtime/Diagnostics/DiagnosticCodes.cs';keys=G/'Runtime/Authoring/Equipment/EquipmentActionKeys.cs'
rows=json.loads((A/'diagnostic-map.json').read_text());d={r['semanticName']:r['wireCode'] for r in rows}
need(len(rows)==len(d)==len(set(d.values()))==309,'Diagnostic registry collision')
need(dict(re.findall(r'public const string (\w+) = "([^"\n]+)";',reg.read_text()))==d,'Diagnostic wire roster differs')
need(dict(re.findall(r'internal const string (\w+) = "([^"\n]+)";',keys.read_text()))=={v:k for k,v in m['uiActionKeys'].items()},'UI key roster differs')
pat=re.compile(r'(?:^|[-_])(?:REF\d|HF\d|WP\d|R7[A-H]|STAGE(?:[A-Z]|[-_][A-Z]|\d)|PHASE\d)',re.I)
remaining=[];removed=[r['method'] for r in m['removedPrivateMethods']];sites=collections.Counter();ui=collections.Counter()
for p in G.rglob('*.cs'):
 if p in (reg,keys) or any(x in ('bin','obj') for x in p.parts):continue
 t=p.read_text(encoding='utf-8-sig')
 for x in re.findall(r'EawDiagnosticsFactory\.(?:Info|Warning|Error)\s*\(\s*"([^"\n]+)"',t):
  if pat.search(x):remaining.append((str(p),x))
 for n in removed:need(not re.search(r'\b'+n+r'\b',t),'Removed method name remains: '+n)
 for n in re.findall(r'DiagnosticCodes\.(\w+)',t):
  if n in d:sites[n]+=1
 for n in re.findall(r'EquipmentActionKeys\.(\w+)',t):ui[n]+=1
need(not remaining,'Residual historical direct factory codes: '+str(remaining))
need(sites==collections.Counter({r['semanticName']:r['allExactSourceSites'] for r in rows}),'Diagnostic site coverage differs')
need(ui==collections.Counter({m['uiActionKeys'][k]:v for k,v in m['uiExactSites'].items()}),'UI site coverage differs')
alias=json.loads((A/'duplicate-report-aliases.json').read_text())['removed']
for r in alias:
 need(not (R/r['path']).exists(),'Duplicate report reappeared: '+r['path']);need(sha(R/r['canonicalPath'])==r['sha256'],'Canonical historical report changed')
lock=json.loads((R/'build/native/source-lock.json').read_text());need(lock['format']=='EPB-NATIVE-INPUTS-2','Incorrect native lock format')
for row in lock['files']:need(sha(R/row['path'])==row['sha256'],'Native lock hash differs: '+row['path'])
files={p.relative_to(R).as_posix() for p in (R/'src').rglob('*') if p.is_file() and not any(x in ('bin','obj') for x in p.relative_to(R).parts)}
need(files=={r['path'] for r in lock['files'] if r['path'].startswith('src/')},'Native source roster differs')
print(json.dumps({'status':'PASS_DEFINED_D_STATIC_SCOPE','diagnostic_codes':len(d),'remaining_historical_direct_factory_codes':len(remaining),'ui_keys':len(ui),'ui_sites':sum(ui.values()),'removed_private_methods':len(removed),'duplicate_report_aliases':len(alias),'native_lock_records':len(lock['files'])},indent=2))
