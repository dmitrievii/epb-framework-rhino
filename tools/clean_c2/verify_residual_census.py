import pathlib,re,collections,json
R=pathlib.Path(__file__).resolve().parents[2];G=R/'src/IVANCALC.Eaw.Grasshopper';A=R/'audit/clean_c2';pat=re.compile(r'(?:^|[-_])(?:REF\d|HF\d|WP\d|R7[A-H]|STAGE(?:[A-Z]|[-_][A-Z]|\d)|PHASE\d)',re.I)
rows=[];ns=collections.Counter();ns_path=collections.Counter();ui=collections.Counter()
for p in G.rglob('*.cs'):
 if 'bin' in p.parts or 'obj' in p.parts:continue
 s=p.read_text(encoding='utf-8-sig');
 for m in re.finditer(r'EawDiagnosticsFactory\.(?:Info|Warning|Error)\s*\(\s*"([^"\n]+)"',s):
  if pat.search(m[1]):rows.append({'wireCode':m[1],'path':p.relative_to(R).as_posix(),'line':s[:m.start()].count('\n')+1})
 if p.is_relative_to(G/'Runtime'):
  for n in re.findall(r'^namespace ([\w.]+)',s,re.M):ns[n]+=1;ns_path[(p.relative_to(G/'Runtime').parts[0],n)]+=1
 if p.name=='ZoneManagerAndAssignmentComponents.cs':
  for m in re.finditer(r'"((?:REF\d+[A-Z0-9]*:|R7[A-H][A-Z0-9]*:)[^"\n]*)"',s):ui[m[1]]+=1
rows.sort(key=lambda r:(r['path'],r['line'],r['wireCode']))
diagnostic=json.dumps({'scope':'Direct literal factory calls matching extended prefix pattern; not a census of other factories, dynamic codes or UI strings','distinct':len({r['wireCode'] for r in rows}),'occurrences':len(rows),'rows':rows},indent=2)
namespaces=json.dumps({'scope':'Grasshopper Runtime source declarations; counts declarations, not types','namespaces':dict(ns),'byFolder':[{'folder':f,'namespace':n,'files':v} for (f,n),v in sorted(ns_path.items())],'historicalUiActionKeyCandidates':len(ui),'uiActionLiteralOccurrences':sum(ui.values()),'uiActionKeyCandidates':dict(sorted(ui.items()))},indent=2)
assert json.loads(diagnostic)==json.loads((A/'residual-diagnostic-census.json').read_text()),'Residual diagnostic census differs'
assert json.loads(namespaces)==json.loads((A/'namespace-census.json').read_text()),'Namespace census differs'
print('PASS residual distinct',len({r['wireCode'] for r in rows}),'occurrences',len(rows),'namespaces',len(ns),'runtime broad',ns['IVANCALC.Eaw.Grasshopper.Runtime'],'ui candidates',len(ui))
