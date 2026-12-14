#!/usr/bin/env python3
"""Read-only CLEAN A inventory. Consumes the immutable manifest, Roslyn scans and bound managed IL dump."""
import argparse, csv, gzip, hashlib, json, pathlib, re, collections, xml.etree.ElementTree as ET, zipfile
p=argparse.ArgumentParser();p.add_argument('root',type=pathlib.Path);p.add_argument('raw',type=pathlib.Path);p.add_argument('out',type=pathlib.Path);p.add_argument('--base-zip',type=pathlib.Path);p.add_argument('--manifest',type=pathlib.Path);a=p.parse_args();root=a.root.resolve();raw=a.raw.resolve();out=a.out.resolve();out.mkdir(parents=True,exist_ok=True)
def read(p):return json.loads(p.read_text(encoding='utf-8-sig'))
def digest(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def write(n,obj): (out/n).write_text(json.dumps(obj,ensure_ascii=False,indent=2,sort_keys=True)+'\n',encoding='utf-8')
def gz(n,obj):
 with gzip.GzipFile(filename=str(out/n),mode='wb',mtime=0) as f:f.write(json.dumps(obj,ensure_ascii=False,separators=(',',':')).encode('utf-8'))
def table(n,rows,keys=None):
 rows=list(rows);keys=keys or list(rows[0]);
 with (out/n).open('w',encoding='utf-8-sig',newline='') as f:
  w=csv.DictWriter(f,fieldnames=keys);w.writeheader();w.writerows(rows)
def path(p):return pathlib.Path(p).relative_to(root).as_posix()
base=read(a.manifest if a.manifest else root/'PACKAGE_MANIFEST.json');files={x['path']:x for x in base['files']};assert all((root/n).stat().st_size==v['bytes'] and digest(root/n)==v['sha256'] for n,v in files.items()),'base manifest mismatch'
lock=read(root/'validation/REF18E_HF4_HF4_RECOVERY/source-lock.json');locked={x['path'] for x in lock['files']};assert all(n in files and files[n]['sha256']==v['sha256'] for v in lock['files'] for n in [v['path']]);hist=read(root/'history/original-index.json');history_live=collections.Counter(x['activePath'] for x in hist['files'].values() if x['activePath'] is not None)
N=read(raw/'contracts-native.json');M=read(raw/'contracts-managed.json');assert not N['parse_errors'] and not M['parse_errors'];profiles={'native-syntax':N,'managed-syntax':M}
# Complete original scan inventories retained in compressed form; stable location union for both profiles.
for mode,d in profiles.items():gz('contracts-'+mode+'.json.gz',d)
T=collections.defaultdict(list);modes=collections.defaultdict(set)
for mode,d in profiles.items():
 for r in d['types']:
  k=(r['id'],r['arity']);modes[k].add(mode)
  if r not in T[k]:T[k].append(r)
pattern=re.compile(r'(?:Ref\d|R\d+H\d|Stage(?:\d+|[A-Z](?=[A-Z]|\d|$))|Phase\d|WP\d|HF\d|Hotfix\d|Repair\d)')
historical={k:rows for k,rows in T.items() if pattern.search(rows[0]['name'])};oldnames={v[0]['name'] for v in historical.values()};allnames=collections.Counter(v[0]['name'] for v in T.values());
idents={ (r['file'],r['offset'],r['name']):r for d in profiles.values() for r in d['identifiers']};byname=collections.defaultdict(list)
for r in idents.values():byname[r['name']].append(r)
anchor_rows={(r['file'],r['line'],r['column'],r['kind'],r['text']):r for d in profiles.values() for r in d['anchors']};anchors_by_file=collections.defaultdict(list)
for r in anchor_rows.values():anchors_by_file[r['file']].append(r)
api_by_id=collections.Counter(r['owner'] for r in N['api']);ser_rows={ (r['file'],r['line'],r['method'],r['receiver'],r['expression']):r for d in profiles.values() for r in d['serialization']};ser_by_owner=collections.Counter(r['owner'] for r in ser_rows.values());gh_by_owner={r['owner']:r for r in N['gh']};roster=read(root/'validation/REF18E_HF4_HF4_RECOVERY/component-roster.json');roster_names=set(roster['concreteComponentTypes'])
# Reference inventory for non-C# inputs, legacy scripts, tests, docs and fixture strings.
# Tokens are exact spelling, not semantic references. Never infer absence of reflection.
external=collections.defaultdict(collections.Counter);literal_sites=collections.defaultdict(int);path_hits=collections.defaultdict(set)
text_suffixes={'.cs','.json','.xml','.csproj','.props','.targets','.sln','.md','.txt','.py','.ps1','.bat','.sh','.csv','.yml','.yaml','.config','.ini','.log','.resx','.toml'}
name_re=re.compile(r'[A-Za-z_][A-Za-z0-9_]*')
for n in files:
 if n.startswith('history/') or pathlib.PurePosixPath(n).suffix.lower() not in text_suffixes:continue
 # Only non-production-source content here; source code occurrences are from Roslyn.
 if n.startswith('src/') and n.endswith('.cs'):continue
 if (root/n).stat().st_size>30_000_000:continue
 s=(root/n).read_text(encoding='utf-8-sig',errors='replace')
 for name,c in collections.Counter(t.group() for t in name_re.finditer(s) if t.group() in oldnames).items():external[name][n]+=c
for r in anchor_rows.values():
 for name in set(t.group() for t in name_re.finditer(r['text']) if t.group() in oldnames):literal_sites[name]+=1
# Project graph: preserve XML conditions, includes and project existence, then separately evaluated MSBuild shape.
projects=[];project_edges=[];src_projects=[]
for n in sorted(files):
 if not n.endswith('.csproj'):continue
 tree=ET.parse(root/n).getroot();project={'path':n,'scope':n.split('/')[0]};projects.append(project)
 if n.startswith('src/'):src_projects.append(n)
 def visit(node,conds=()):
  cond=tuple(x for x in (*conds,node.attrib.get('Condition','')) if x);tag=node.tag.rsplit('}',1)[-1]
  if tag in ('ProjectReference','PackageReference','EmbeddedResource','Compile','AdditionalFiles','Content','None') and node.attrib.get('Include'):
   inc=node.attrib['Include'];exact=tag=='ProjectReference' and not any(x in inc for x in '*$;')
   dest=(root/pathlib.PurePosixPath(n).parent/inc.replace('\\','/')).resolve() if exact else None
   project_edges.append({'project':n,'kind':tag,'include':inc,'conditions':' AND '.join(cond),'target':path(dest) if dest and dest.is_relative_to(root) else '', 'exists':str(dest.is_file()) if dest else 'not_evaluated','logical_name':node.attrib.get('LogicalName','') or (node.findtext('LogicalName') or '')})
  for child in node:visit(child,cond)
 visit(tree)
table('project-edges.csv',project_edges);write('project-graph.json',{'projects':projects,'edges':project_edges,'limitation':'XML declaration inventory incl. conditional edges, not unconditional reachability. Native/managed evaluated GH items stored separately.'})
compiled={}
for mode in ('managed','native'):
 d=read(raw/('msbuild-'+mode+'.json'));items={k:[{'identity':r['Identity'],'path':path(pathlib.Path(r['FullPath'])) if pathlib.Path(r['FullPath']).is_relative_to(root) else r['Identity'],'logical_name':r.get('LogicalName',''),'link':r.get('Link','')} for r in v] for k,v in d['Items'].items()};compiled[mode]={r['path'] for r in items['Compile']};write('grasshopper-msbuild-'+mode+'.json',{'properties':d['Properties'],'items':items,'scope':'evaluation only; not native compilation' if mode=='native' else 'managed GH project evaluation; referenced projects separate'})
# IL is compiled evidence for managed method-reference dependencies, not runtime reachability.
il=read(raw/'managed-il.json');assert not il['issues'];asm={r['assembly'] for r in il['assemblies']};ec=collections.Counter();tc=collections.Counter();target_counts=collections.Counter();outs=collections.Counter();internal=0
for e in il['edges']:
 k=(e['assembly'],e['targetAssembly'],e['opcode']);outs[k]+=1
 if e['targetAssembly'] in asm:
  internal+=1;ec[(e['assembly'],e['source'],e['targetAssembly'],e['target'],e['opcode'])]+=1
  st=e['source'].rsplit('::',1)[0];tt=e['target'].rsplit('::',1)[0];tc[(e['assembly'],st,e['targetAssembly'],tt)]+=1;target_counts[tt.replace('+','.')]+=1
# Full resolved method inventory and grouped project-internal edges, compressed to keep archive compact.
gz('managed-metadata.json.gz',{'scope':il['scope'],'assemblies':il['assemblies'],'types':il['types'],'methods':il['methods'],'issues':il['issues']})
gz('managed-method-reference-graph.json.gz',{'scope':il['scope'],'columns':['sourceAssembly','sourceMethod','targetAssembly','targetMethod','opcode','sites'],'edges':[[*k,v] for k,v in sorted(ec.items())]})
gz('managed-type-reference-graph.json.gz',{'scope':'Grouped observed IL method-token edges. Not all type uses; generic TypeSpec targets may be unresolved; no reflection or dynamic dispatch closure.','columns':['sourceAssembly','sourceType','targetAssembly','targetType','sites'],'edges':[[*k,v] for k,v in sorted(tc.items())]})
table('managed-assembly-edges.csv',[dict(source_assembly=k[0],target_assembly=k[1],opcode=k[2],sites=v) for k,v in sorted(outs.items())]);write('managed-assemblies.json',il['assemblies']);
# Draft semantic naming proposals. Automatic suggestions deliberately not approved; names are reviewed against actual ownership before CLEAN B.
overrides={
'Ref15b4Hf7Hf4Hf1SourceRoster':'AhuSourceRegistry','Ref15b4Hf7Hf4Hf1Settlement':'AhuEnergySettlement','Ref15b4Hf2cHf5HeatingBranches':'AhuHeatingCircuitBinding','Ref15b3Hf5IndependentDhw':'IndependentDhwSystems','Ref15b3Hf4RecoverableHeat':'DhwHeatRecovery','Ref18AhuWorkspace':'AhuWorkspace','Ref18AhuWorkspaceDialog':'AhuWorkspaceDialog','Ref18BuildingWorkspace':'BuildingWorkspace','Ref17DeviceEditor':'EquipmentEditor','Ref17EditTransaction':'EquipmentEditTransaction','Ref17UiPresentation':'EquipmentUiPresentation','StageJ5AhuGeneratorCoupling':'AhuGeneratorCoupling','R7H6CanonicalGraph':'BuildingEquipmentGraph','R7H6CoupledHour':'CoupledHourlySolver','R7H6MonthlyEquipmentBinding':'MonthlyEquipmentBinding','R7H6EnergyLedger':'EnergyLedger','R7H6NativeCalculate':'PhysicalHourlyCalculationCoordinator','StageCCalculateRuntime':'BuildingEnergyCalculationCoordinator','StageCEpbModelComponent':'EpbModelComponent','Phase44ComponentRuntime':'AustrianEnergyAssessmentCoordinator','Phase44CalculationExecution':'EnergyAssessmentExecution','Phase44CalculationWorker':'EnergyAssessmentWorker','Phase44ModelValidation':'EnergyAssessmentModelValidation','Phase43ModelDefinitions':'BuildingModelDefinitions','Phase43ComponentRuntime':'BuildingModelComponentRuntime','Phase45ComponentRuntime':'AuditEvidenceComponentRuntime','Phase42ComponentRuntime':'ConstructionComponentRuntime','Phase46ComponentRuntime':'ResultPresentationComponentRuntime','WP21R2CSameHourHydronicSource':'FixedSpeedSingleBranchHydronicHourSource','WP21R2E1UnifiedPhysicalMonth':'PhysicalDeviceEnergyMonthlyProjector','En16798Part51StageJCalculateBridge':'VentilationHourlyCouplingAdapter','StageGEn15316C3SharedHydraulicsRuntime':'En15316SharedHydraulicsRuntime','StageGEn15316AnnexC4PhysicalRuntime':'En15316AnnexC4EmitterRuntime','StageHUniversalHourlyGenerationRuntime':'HourlyGenerationRuntime','Ref5wMonth':'HourlyDiagnosticMonth','R7H6Ventilation':'CoupledVentilationState','R7H6Performance':'CoupledHourlyPerformance','R7H6Comfort':'HourlyComfortEvaluation','R7H6Envelope':'CoupledEnvelopeEvaluation','R7H6Distribution':'PhysicalDistributionRuntime','R7H6Lighting':'BuildingLightingRuntime','R7H6MoistAir':'MoistAirRuntime','Ref15b4Hf1bReversible':'ReversibleHeatPumpBinding','Ref15b3Hf7MonthlyBinding':'DhwMonthlyBinding','Ref15b3Hf6ServiceScope':'DhwServiceScope','Ref15b3Hf1TankSource':'DhwTankSource','Ref15b3Hf3Circulation':'DhwCirculation','Ref15b3Hf3PotablePipe':'DhwPotablePipe','Ref15b3Hf5StorageRecovery':'DhwStorageRecovery','Ref15b4Hf1fSharedAuthoring':'SharedCoolingAuthoring','Ref15b4Hf1eCapacityDispatch':'CoolingCapacityDispatch','Ref15b4Hf2cHf3MonthlySources':'AhuMonthlySources','Ref15b4Hf2cHf4HeatingDialog':'AhuHeatingSourceDialog','Ref15b4Hf2cHf4HeatingSources':'AhuHeatingSources','Ref15b4Hf2ddSharedHeating':'AhuSharedHeating','Ref15b4Hf2dProfileSources':'AhuProfileSources','Ref15b4Hf2qAhuProjection':'AhuNormativeProjection','Ref15b4Hf7Hf3Vav':'AhuVavControl','Ref15b4Hf7Hf3Hf2RltOnly':'AhuOnlyCoolingBinding','Ref15b4Hf7Hf2bHf3Hydronic':'FanCoilHydronicBinding','Ref15b4Hf7Hf2bHf2AcceptedDelivery':'FanCoilAcceptedDelivery','Stage6G3R1Hour':'ElectricalBusHour','Stage6G3R1Month':'ElectricalBusMonth','Stage6G3R1Technology':'ElectricalBusTechnology'}
# Strip only identifiable development prefixes; preserve physical/normative qualifiers.
release_prefix=re.compile(r'^(?:Ref\d+[a-z0-9]*(?:(?:Hf|HF|Rc|RC)\d+[a-z0-9]*)*|R\d+H\d+(?:[A-Z]\d*)?(?=[A-Z]|$)|Stage(?:\d+(?:[A-Z]\d+)?(?:R\d+)?|[A-Z]\d*)|Phase\d+|WP\d+R\d+(?:[A-Z]\d*)?(?=[A-Z]|$)|HF\d+|Hotfix\d+|Repair\d+)')
# Infixed markers are allowed only after known semantic prefixes. H5056 phase semantics intentionally require manual review.
def suggestion(n):
 if n in overrides:return overrides[n],'contextual_draft'
 if re.match(r'^H5056Phase\d',n):return '', 'normative_finding_semantics_review'
 pre='';rem=n
 for x in ('EawIso52016','En16798Part51','H5056En48','Eaw'):
  if rem.startswith(x) and pattern.search(rem[len(x):]):pre=x;rem=rem[len(x):];break
 while True:
  v=release_prefix.sub('',rem,count=1)
  if v==rem:break
  rem=v
 cand=pre+rem
 if cand==n or len(rem)<3 or not rem[:1].isupper() or pattern.search(cand):return '', 'context_required'
 if rem in {'Month','Hour','Technology','Finding','SemanticState','ComponentRuntime','Runtime','Draft','State','Result','Binding','Dialog','Projection','Authoring','Ventilation','Performance','Envelope','Distribution','Comfort','Hydronic','Reversible','Storage','Generation','Capacity','Model','Inputs'}:return '', 'context_required'
 return cand,'suffix_based_draft'
proposed={k:suggestion(v[0]['name']) for k,v in historical.items()};candidate_count=collections.Counter(v[0] for v in proposed.values() if v[0]);registry=[]
for k,rows in sorted(historical.items()):
 r=rows[0];name=r['name'];c,basis=proposed[k];id=r['id'];locs=sorted({f"{v['file']}:{v['line']}" for v in rows});pfiles={v['file'] for v in rows};refs=byname[name];decs=[x for x in refs if x['role'] in ('type_declaration','delegate_declaration')];other=[x for x in refs if x['role'] not in ('type_declaration','delegate_declaration','constructor_declaration')];flag=[]
 if id in gh_by_owner or id in roster_names:flag.append('GH_GUID_OR_ROSTER')
 if any('public' in v['modifiers'].split() or 'protected' in v['modifiers'].split() for v in rows):flag.append('PUBLIC_OR_PROTECTED_DECLARATION')
 if ser_by_owner[id] or literal_sites[name]:flag.append('SERIALIZATION_OR_LITERAL_ANCHOR')
 if len(modes[k])==1:flag.append('CONDITIONAL_PROFILE')
 if external[name]:flag.append('EXTERNAL_TEXT_REFERENCES')
 if any(history_live[f] for f in pfiles):flag.append('HISTORY_ACTIVE_POINTER')
 if c and (allnames[c] or candidate_count[c]>1):flag.append('NAME_COLLISION')
 if not c:flag.append('NO_PROPOSED_NAME')
 if allnames[name]>1:flag.append('OLD_SIMPLE_NAME_AMBIGUITY')
 domain='Other runtime'
 for term,group in [(r'(Ahu|Ventilation|Vav|Cav|Rlt|AirNetwork|Co2|MoistAir|Airflow|AirHeater|Humidifier)','AHU and ventilation'),(r'(Dhw|Potable|Tank)','DHW and storage'),(r'(Cooling|Chiller|FanCoil|Reversible)','Cooling'),(r'(Heating|Boiler|HeatPump|Hydronic|Hydraulic|Pump|Distribution|Emitter)','Heating and distribution'),(r'(Solar|Shading|Facade|Glazing|Window|Opaque|Envelope|Construction|Material)','Envelope and solar'),(r'(Electrical|Pv|Chp|Lighting|Battery|Wind|Meter|Luminaire)','Electrical and renewables'),(r'(H505|At2025|National|Oib|Reference|Normative|Reporting)','Normative and reporting'),(r'(Component|Dialog|Workspace|Editor|Authoring|Ui)','Host and authoring'),(r'(Calculate|Solver|Coupl|Graph|Dispatch|Settlement|Ledger|Execution|Allocation)','Orchestration and balance')]:
  if re.search(term,name,re.I):domain=group;break
 risk='CRITICAL' if ('GH_GUID_OR_ROSTER' in flag or 'SERIALIZATION_OR_LITERAL_ANCHOR' in flag) else 'HIGH' if ('PUBLIC_OR_PROTECTED_DECLARATION' in flag or 'CONDITIONAL_PROFILE' in flag or 'NAME_COLLISION' in flag or 'NO_PROPOSED_NAME' in flag) else 'REVIEW'
 registry.append(dict(old_id=id,arity=k[1],old_name=name,proposed_name=c,proposal_basis=basis,domain=domain,risk=risk,flags=';'.join(flag),approval='NOT_APPROVED',modifiers=r['modifiers'],profiles=';'.join(sorted(modes[k])),declaration_sites=';'.join(locs),source_identifier_sites=len(refs),nondeclaration_identifier_sites=len(other),external_files=len(external[name]),external_token_sites=sum(external[name].values()),managed_internal_target_sites=target_counts[id],guid=gh_by_owner.get(id,{}).get('guid',''),serialization_sites=ser_by_owner[id],literal_anchor_sites=literal_sites[name],historical_active_paths=sum(history_live[f] for f in pfiles)))
table('semantic-naming-registry.csv',registry);write('semantic-naming-registry.json',registry)
# Historical identifiers beyond types, including members and locals; exact positions remain in the compressed Roslyn scans.
member_rows=[]
for name,rows in sorted(byname.items()):
 declarations=collections.Counter(r['role'] for r in rows if r['role'] not in ('reference_or_other','constructor_declaration'));member_rows.append(dict(identifier=name,occurrences=len(rows),files=len({r['file'] for r in rows}),declaration_roles=';'.join(f'{k}:{v}' for k,v in sorted(declarations.items())),owners=';'.join(sorted({r['owner'] for r in rows if r['role'] not in ('reference_or_other','constructor_declaration')})),review='TYPE_REGISTRY' if name in oldnames else 'REVIEW_IDENTIFIER_NOT_BLIND_REPLACE'))
table('historical-identifier-inventory.csv',member_rows);table('external-name-references.csv',[dict(identifier=n,path=f,token_sites=c) for n,v in sorted(external.items()) for f,c in sorted(v.items())],['identifier','path','token_sites'])
# Every active package file has a disposal policy. Never declare a source file dead in A.
byhash=collections.defaultdict(list)
for n,v in files.items():byhash[v['sha256']].append(n)
# Freeze validator, numeric reference corpus and current source. Whole manifest freeze also covers transitive dependencies.
refset={n for n in files if n.startswith('validation/REF18E_HF3/evidence/') or n=='validation/compact/hourly-baseline.json'}
current_prefixes=('validation/compact/','validation/REF18E_HF4_HF4_RECOVERY/','validation/REF18E_HF1/','validation/REF14F8/','validation/REF15B1/','validation/REF16B_COMPLETION/','validation/REF16C/','validation/REF18E_HF3/evidence/')
policy={};inventory=[]
for n,v in sorted(files.items()):
 scope=n.split('/')[0];dup=len(byhash[v['sha256']]);
 if n.startswith('src/'):action='KEEP_SOURCE';reason='Production/standalone source; no deletion in CLEAN A'
 elif n in refset:action='FREEZE_NUMERICAL_REFERENCE';reason='Active comparison baseline'
 elif n.startswith('history/'):action='KEEP_HISTORY';reason='Original provenance; active-path pointers must be detached before edits'
 elif n.startswith(current_prefixes) or n in {'VALIDATE.bat','VALIDATE.sh','START.bat','global.json','Directory.Build.props','IVANCALC.Eaw.sln','README_COMPACT.md','validation/stage_j_two_zone_frozen_network.json'}:action='KEEP_CURRENT_VALIDATION_OR_BUILD';reason='Current runner or direct support; transitive closure not fully proven'
 elif scope in {'normative-data','normative_reference','reference','reference_packages','references','specification'}:action='REVIEW_NORMATIVE_AND_CONTRACT';reason='Potential normative or serialized contract dependency; preserve until verified'
 elif scope in {'scripts','tools','tests','validation'}:action='REVIEW_LEGACY_TOOL_OR_TEST';reason='Potential legacy tool/test; runtime and path dependencies must be demonstrated'
 elif scope in {'reports','audit','audit_inventory','docs'}:action='REVIEW_DOCUMENT_CONSOLIDATION';reason='Possible redundant reporting; retain provenance and required citations'
 else:action='REVIEW_ROOT_OR_RESOURCE';reason='Do not remove until build/runner and history path dependencies reviewed'
 if dup>1 and action.startswith('REVIEW'):action='REVIEW_DUPLICATE_OR_'+action.removeprefix('REVIEW_')
 policy[n]=action
 inventory.append(dict(path=n,bytes=v['bytes'],sha256=v['sha256'],policy=action,reason=reason,duplicate_group_size=dup,native_source_lock=int(n in locked),historical_active_path_references=history_live[n],native_gh_compile=int(n in compiled['native']),managed_gh_compile=int(n in compiled['managed'])))
table('package-file-inventory.csv',inventory)
# Exact duplicate groups, no deletion until caller paths are migrated. Estimate conservative maximum compressed payload, not actual removable bytes.
compressed={}
if a.base_zip:
 with zipfile.ZipFile(a.base_zip) as z:compressed={r.filename:r.compress_size for r in z.infolist() if not r.is_dir()}
duplicate_rows=[];duplicate_groups=0;dup_copies=dup_bytes=dup_compressed=0
for h,ns in sorted(byhash.items()):
 if len(ns)<2:continue
 duplicate_groups+=1;dup_copies+=len(ns)-1;dup_bytes+=(len(ns)-1)*files[ns[0]]['bytes'];cs=[compressed.get(n,0) for n in ns];dup_compressed+=sum(cs)-min(cs)
 for n in sorted(ns):duplicate_rows.append(dict(sha256=h,path=n,bytes=files[n]['bytes'],zip_payload_bytes=compressed.get(n,''),group_size=len(ns),policy=policy[n],source_lock=int(n in locked),history_pointers=history_live[n],deletion='NOT_AUTHORIZED'))
table('duplicate-content-groups.csv',duplicate_rows)
# Candidates without observed name references: not dead-code conclusions. Public API/conditional/serialization flags are blockers.
legacy=[dict(old_id=r['old_id'],old_name=r['old_name'],source_file=r['declaration_sites'],reason='No nondeclaration exact name occurrence or internal bound method target seen; reflection/native/external use still unproven',risk=r['risk'],flags=r['flags'],external_files=r['external_files'],status='REVIEW_ONLY_NOT_DELETION') for r in registry if not r['nondeclaration_identifier_sites'] and not r['managed_internal_target_sites']]
table('unreferenced-name-review.csv',legacy,['old_id','old_name','source_file','reason','risk','flags','external_files','status'])
# Compatibility anchors, preserve GH GUIDs exactly; exact JSON/contract/resource names are frozen, never global replace.
assert len({r['guid'] for r in N['gh']})==len(N['gh']) and all(r['guid'] for r in N['gh'])
table('grasshopper-guid-freeze.csv',[dict(owner=r['owner'],guid=r['guid'],file=r['file'],line=r['line'],port_count=r['port_count'],concrete_roster=int(r['owner'] in roster_names),status='PRESERVE') for r in N['gh']]);write('grasshopper-port-contracts.json',N['gh']);gz('serialization-anchor-freeze.json.gz',{'sites':list(ser_rows.values()),'additional_anchors':list(anchor_rows.values())})
table('numeric-reference-freeze.csv',[dict(path=n,sha256=files[n]['sha256'],bytes=files[n]['bytes']) for n in sorted(refset)])
# Original manifest copy is intentional: it is the immutable input identity for future comparisons.
write('BASE_MANIFEST.json',base);write('source-freeze.json',{'scope':'All original src files, unchanged at CLEAN A; future refactor must use explicit old/new map and numerical regression','files':[files[n] for n in sorted(files) if n.startswith('src/')],'numericReferences':[files[n] for n in sorted(refset)],'nativeLock':files['validation/REF18E_HF4_HF4_RECOVERY/source-lock.json'],'historyIndex':files['history/original-index.json'],'componentRoster':files['validation/REF18E_HF4_HF4_RECOVERY/component-roster.json']})
write('history-active-path-dependencies.json',{'scope':'Before moving/modifying/removing any active path, materialize original bytes into content-addressed history and update original-index; verify all original files. No changes made in A.','paths':[dict(path=n,original_records=v) for n,v in sorted(history_live.items())]})
summary={'status':'AUDIT_COMPLETE_RENAME_NOT_STARTED','base_entries':len(files),'source_files':sum(n.startswith('src/') for n in files),'source_projects':len(src_projects),'all_csproj':len(projects),'project_reference_declarations':sum(e['kind']=='ProjectReference' for e in project_edges),'missing_literal_project_references':sum(e['kind']=='ProjectReference' and e['exists']=='False' for e in project_edges),'source_cs':N['source_count'],'native_compile_files':len(compiled['native']),'managed_gh_compile_files':len(compiled['managed']),'unique_type_ids_with_arity':len(T),'historical_type_ids':len(historical),'historical_type_files':len({r['file'] for rows in historical.values() for r in rows}),'historical_filename_cs':sum(n.startswith('src/') and n.endswith('.cs') and bool(pattern.search(pathlib.PurePosixPath(n).stem)) for n in files),'historical_public_declarations':sum(any('public' in x['modifiers'].split() for x in rows) for rows in historical.values()),'historical_gh_guid_owners':sum(k[0] in gh_by_owner for k in historical),'historical_types_with_draft_name':sum(bool(r['proposed_name']) for r in registry),'historical_types_requiring_context':sum(not r['proposed_name'] for r in registry),'draft_collision_rows':sum('NAME_COLLISION' in r['flags'] for r in registry),'risk_counts':dict(collections.Counter(r['risk'] for r in registry)),'distinct_historical_identifier_tokens':len(byname),'historical_identifier_locations':len(idents),'native_guid_sites':len(N['gh']),'native_unique_guids':len({r['guid'] for r in N['gh']}),'concrete_component_roster':len(roster_names),'serialization_site_union':len(ser_rows),'additional_anchor_union':len(anchor_rows),'managed_assemblies':len(asm),'managed_method_definitions':len(il['methods']),'managed_il_method_token_sites':len(il['edges']),'managed_internal_token_sites':internal,'managed_internal_grouped_edges':len(ec),'managed_il_scan_issues':len(il['issues']),'native_parse_errors':N['parse_errors'],'managed_parse_errors':M['parse_errors'],'legacy_name_review_candidates':len(legacy),'duplicate_groups':duplicate_groups,'duplicate_extra_copies':dup_copies,'duplicate_extra_bytes_uncompressed':dup_bytes,'duplicate_max_zip_payload_savings':dup_compressed if a.base_zip else None,'native_locked_files':len(locked),'history_active_paths':len(history_live),'history_active_src_paths':sum(n.startswith('src/') for n in history_live),'numeric_reference_files':len(refset),'file_policy_counts':dict(collections.Counter(policy.values())),'production_source_changes':0,'native_runtime_qualified':False}
write('AUDIT_SUMMARY.json',summary);print(json.dumps(summary,ensure_ascii=False,indent=2))
