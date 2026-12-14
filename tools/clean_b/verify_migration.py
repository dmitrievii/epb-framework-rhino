#!/usr/bin/env python3
"""Re-scan live source; compare immutable identifiers and reference data to CLEAN A."""
import collections,csv,gzip,hashlib,json,os,pathlib,re,subprocess,tempfile
R=pathlib.Path(__file__).resolve().parents[2]; D=os.environ.get('DOTNET','dotnet'); A=R/'audit/clean_a'
with tempfile.TemporaryDirectory(prefix='epb-clean-b-audit-') as tmp:
 t=pathlib.Path(tmp);out=t/'scanner';subprocess.run([D,'build',str(R/'tools/clean_a/ContractScanner'),'-c','Release','-o',str(out),'-v:q'],check=True,cwd=R)
 data={}
 for mode,define in [('native','MONOLITHIC_GHA'),('managed','GRASSHOPPER_STUBS')]:
  p=t/(mode+'.json');subprocess.run([D,str(out/'ContractScanner.dll'),str(R),str(p),define],check=True,cwd=R);data[mode]=json.loads(p.read_text())
 with gzip.open(A/'contracts-native-syntax.json.gz','rt') as f:old=json.load(f)
 oldgh={x['guid']:x for x in old['gh']};newgh={x['guid']:x for x in data['native']['gh']}
 def ports(row):return [{k:v for k,v in p.items() if k not in ('file','line')} for p in row['ports']]
 if oldgh.keys()!=newgh.keys() or any(ports(oldgh[k])!=ports(newgh[k]) for k in oldgh):raise RuntimeError('GUID or port contract changed')
 with (A/'numeric-reference-freeze.csv').open(encoding='utf-8-sig') as f:refs=list(csv.DictReader(f))
 if any(hashlib.sha256((R/x['path']).read_bytes()).hexdigest()!=x['sha256'] for x in refs):raise RuntimeError('Frozen numeric references changed')
 names={r['name'] for d in data.values() for r in d['identifiers']};histtypes={r['id'] for d in data.values() for r in d['types'] if r['name'] in names};extra={r['id'] for d in data.values() for r in d['types'] if re.match(r'^R7[C-F]',r['name'])}
 if histtypes:raise RuntimeError('CLEAN A historical type names remain: '+str(sorted(histtypes)))
 print(json.dumps({'status':'PASS_DEFINED_MIGRATION_SCOPE','campaign_complete':False,'guid_preserved':len(oldgh),'port_definitions_preserved':sum(len(x['ports']) for x in oldgh.values()),'numerical_baseline_files_preserved':len(refs),'remaining_identifier_names':sorted(names),'additional_R7C_F_types':sorted(extra),'native_runtime':'NOT_RUN'},indent=2))
