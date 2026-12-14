#!/usr/bin/env python3
import pathlib,json,hashlib,re,collections,csv
R=pathlib.Path(__file__).resolve().parents[2];A=R/'audit/clean_c2';G=R/'src/IVANCALC.Eaw.Grasshopper'
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
def need(c,m):
 if not c:raise RuntimeError(m)
snapshot=json.loads((A/'source-snapshot.json').read_text());files={p.relative_to(R).as_posix():sha(p) for p in (R/'src').rglob('*') if p.is_file() and not any(x in ('bin','obj') for x in p.relative_to(R).parts)}
need(files==snapshot['files'],'C2 source snapshot changed')
reg=G/'Runtime/Diagnostics/DiagnosticCodes.cs';s=reg.read_text();rows=json.loads((A/'diagnostic-map.json').read_text());mapping={r['semanticName']:r['wireCode'] for r in rows}
need(len(rows)==len(mapping)==len(set(mapping.values()))==258,'Registry collision')
old=collections.Counter(r['code'] for r in csv.DictReader((R/'audit/clean_c/remaining-diagnostic-code-registry.csv').open()));need(old==collections.Counter({r['wireCode']:r['factorySites'] for r in rows}),'Frozen factory roster differs')
need(dict(re.findall(r'public const string (\w+) = "([^"\n]+)";',s))==mapping,'Registry constants differ')
seen=collections.Counter();sites=collections.Counter()
for p in G.rglob('*.cs'):
 if p==reg or any(x in ('bin','obj') for x in p.parts):continue
 t=p.read_text(encoding='utf-8-sig');need(not any('"'+c+'"' in t for c in mapping.values()),'Old registered literal outside registry: '+str(p))
 for name in re.findall(r'DiagnosticCodes\.(\w+)',t):
  if name in mapping:seen[name]+=1
 for name in re.findall(r'EawDiagnosticsFactory\.(?:Error|Warning|Info)\s*\(\s*DiagnosticCodes\.(\w+)',t):
  if name in mapping:sites[name]+=1
need(seen==collections.Counter({r['semanticName']:r['allExactSourceSites'] for r in rows}),'Reference coverage differs')
need(sites==collections.Counter({r['semanticName']:r['factorySites'] for r in rows}),'Factory site coverage differs')
for path in ('src/IVANCALC.Eaw.Grasshopper/Runtime','src/IVANCALC.Eaw.Grasshopper/Components','src/IVANCALC.Eaw.Orchestration','src/IVANCALC.Eaw.BuildingIntegration'):
 need(not list((R/path).glob('*.cs')),'Flat source file: '+path)
lock=json.loads((R/'validation/REF18E_HF4_HF4_RECOVERY/source-lock.json').read_text());need(lock['stage']=='EPB_CLEAN_C2' and lock['parent']=='EPB_CLEAN_C','Incorrect native stage')
need(set(files)=={r['path'] for r in lock['files'] if r['path'].startswith('src/')},'Native source roster differs')
for row in lock['files']:need(sha(R/row['path'])==row['sha256'],'Native lock hash differs: '+row['path'])
print(json.dumps({'status':'PASS_C2_SOURCE_STRUCTURE_AND_REGISTRY','source_files':len(files),'unchanged_source_files':len(files)-len(snapshot['changed'])-len(snapshot['added']),'changed_source_files':len(snapshot['changed']),'added_source_files':len(snapshot['added']),'registered_codes':len(mapping),'direct_factory_sites':sum(sites.values()),'all_exact_reference_sites':sum(seen.values()),'native_lock_records':len(lock['files'])},indent=2))
