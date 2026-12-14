#!/usr/bin/env python3
"""Reproducible source-only WP-22 audit package and evidence ZIP builder."""
import argparse,hashlib,json,zipfile,shutil
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('--baseline',required=True);p.add_argument('--source',required=True);p.add_argument('--results',required=True);p.add_argument('--dest',required=True);a=p.parse_args();
b=Path(a.baseline);src=Path(a.source);res=Path(a.results);dest=Path(a.dest);dest.mkdir(parents=True,exist_ok=True)
def sha_bytes(d):return hashlib.sha256(d).hexdigest()
def sha_file(p):return hashlib.sha256(p.read_bytes()).hexdigest()
source_map={}
for fp in sorted((src/'tools/wp22_dependency_audit').rglob('*')):
 if not fp.is_file() or any(x in fp.parts for x in ('obj','bin','__pycache__')):continue
 source_map[fp.relative_to(src).as_posix()]=fp.read_bytes()
for name,fn in [('WP22_R1_AUDIT_REPORT.md','WP22_R1_AUDIT_REPORT.md'),('WP22_R1_GAP_REGISTER.csv','WP22_R1_GAP_REGISTER.csv'),('WP22_R1_PHYSICAL_CONTRACTS.csv','WP22_R1_PHYSICAL_CONTRACTS.csv')]:
 source_map[name]=(res/fn).read_bytes()
readme='''# WP-22 R1 — source-anchored calculation dependency graph audit

The `tools/wp22_dependency_audit/` directory contains a portable Roslyn syntax extractor, a source-anchored physical graph builder, conditional physical-SCC analysis, an offline HTML viewer builder, a report writer and a regression validator. It changes **no production physical algorithms**.

Baseline: WP21_R2_STAGE_E_R1_FULL_SOURCE_CANDIDATE_20261117.zip.

- `WP22_R1_AUDIT_REPORT.md`: qualified source review and known limitations.
- `WP22_R1_GAP_REGISTER.csv`: architectural gaps vs review questions.
- `WP22_R1_PHYSICAL_CONTRACTS.csv`: explicitly named / unit-traceable high-value quantities (not all 22k C# members).
- Generated graph JSON, GraphML, CSVs, SVGs and offline HTML viewer: distributed separately in `WP22_R1_GRAPH_EVIDENCE_20261117.zip`.

Reproduce (requires .NET 8 SDK, Python + networkx, optional Graphviz):

```
dotnet run --project tools/wp22_dependency_audit/RoslynExtractor/RoslynExtractor.csproj -c Release -- . /tmp/wp22_roslyn.json
python tools/wp22_dependency_audit/build_graph.py --source . --roslyn /tmp/wp22_roslyn.json --out /tmp/wp22_graph
python tools/wp22_dependency_audit/build_viewer.py /tmp/wp22_graph
python tools/wp22_dependency_audit/write_report.py /tmp/wp22_graph .
python tools/wp22_dependency_audit/validate_graph.py . /tmp/wp22_graph
dot -Tsvg /tmp/wp22_graph/WP22_R1_L0.dot -o /tmp/wp22_graph/WP22_R1_L0.svg
sfdp -Tsvg /tmp/wp22_graph/WP22_R1_L1.dot -o /tmp/wp22_graph/WP22_R1_L1.svg
```

The Roslyn pass is intentionally syntactic; it is not a semantic compilation graph. Physical edges have file:line source anchors but no new runtime-instrumented producer/consumer events. The all-potential-opt-in SCC is NOT an all-modes annual qualification. The original national H5050/AC source limitations remain HOLD.
'''
source_map['WP22_R1_README.md']=readme.encode()
manifest={'release':'WP22_R1_STATIC_SOURCE_AUDIT','baseline_file':b.name,'baseline_sha256':sha_file(b), 'new_files':{k:sha_bytes(v) for k,v in sorted(source_map.items())},'physical_algorithms_modified':False,'status':'STATIC_AUDIT_PASS_RUNTIME_SCC_HOLD'}
source_map['WP22_R1_SOURCE_MANIFEST.json']=(json.dumps(manifest,indent=2,sort_keys=True)+'\n').encode()
with zipfile.ZipFile(b) as z:
 oldpaths={i.filename for i in z.infolist()}
 assert not oldpaths.intersection(source_map),oldpaths.intersection(source_map)
 assert len(oldpaths)==len(z.infolist()),'baseline duplicate archive paths'
 full=dest/'WP22_R1_FULL_SOURCE_CANDIDATE_20261117.zip'
 with zipfile.ZipFile(full,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=6,allowZip64=True) as f:
  for i in z.infolist():f.writestr(i,z.read(i.filename))
  for k,v in sorted(source_map.items()):f.writestr(k,v)
patch=dest/'WP22_R1_PATCH_OVER_STAGE_E_R1_20261117.zip'
with zipfile.ZipFile(patch,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=6) as z:
 for k,v in sorted(source_map.items()):z.writestr(k,v)
# L2 syntax call graph exports as GraphML (static C# only)
import networkx as nx
rt=json.loads((res/'WP22_R1_ROSLYN_SYNTAX_GRAPH.json').read_text())
g=nx.DiGraph()
for t in rt['types']:g.add_node(t['Id'],type=t['Kind'],file=t['File'],line=t['Line'],is_static=bool(t['IsStatic']))
for c in rt['calls']:
 if c['Confidence']!='unique_type_qualifier' or c['Target']=='' or c['Caller']==c['Target']:continue
 if g.has_edge(c['Caller'],c['Target']):g[c['Caller']][c['Target']]['call_count']+=1
 else:g.add_edge(c['Caller'],c['Target'],call_count=1,evidence_file=c['File'],evidence_line=c['Line'],confidence='SYNTAX_ONLY')
nx.write_graphml(g,res/'WP22_R1_L2_TYPE_CALL_GRAPH.graphml')
# Evidence archive contains machine-readable source/contract and all visual outputs, not production binaries.
evidence=dest/'WP22_R1_GRAPH_EVIDENCE_20261117.zip'
with zipfile.ZipFile(evidence,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=6,allowZip64=True) as z:
 for fp in sorted(res.glob('WP22_R1_*')):
  if fp.suffix in ('.dot','.svg','.csv','.json','.graphml','.html','.md','.txt') and fp.name!='viewer_syntax_check.js':
   z.write(fp,fp.name)
 for fn in ('Program.cs','RoslynExtractor.csproj'):
  z.write(src/'tools/wp22_dependency_audit/RoslynExtractor'/fn,'RoslynExtractor/'+fn)
 for fn in ('build_graph.py','build_viewer.py','write_report.py','validate_graph.py'):
  z.write(src/'tools/wp22_dependency_audit'/fn,'audit_scripts/'+fn)
 z.writestr('WP22_R1_SOURCE_MANIFEST.json',source_map['WP22_R1_SOURCE_MANIFEST.json'])
for f in (full,patch,evidence):
 with zipfile.ZipFile(f) as z:
  assert z.testzip() is None,f
  assert len(set(z.namelist()))==len(z.namelist()),f
  print(f.name, 'files',len(z.namelist()),'sha256',sha_file(f),'bytes',f.stat().st_size)
assert len(source_map)>=8
print('BASELINE unchanged: only new tools, data, and reports in SOURCE PATCH')
