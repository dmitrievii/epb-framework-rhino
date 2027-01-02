#!/usr/bin/env python3
"""One-command managed qualification. Native Rhino remains a separate gate."""
import argparse, datetime, hashlib, json, os, pathlib, re, shutil, subprocess, sys, tempfile, zipfile
from campaign_control import AttemptRunner
ROOT=pathlib.Path(__file__).resolve().parents[2]; V=ROOT/'validation'; C=V/'compact'; BASE=V/'baselines/monthly'; S=V/'suites'; D=str(ROOT/'build/local_dotnet.cmd') if os.environ.get('EPB_LOCAL_SDK')=='1' else os.environ.get('DOTNET','dotnet')
sys.path.insert(0,str(ROOT))
from build.receipt_qualification import differences, is_blocking
P=argparse.ArgumentParser(); modes=P.add_mutually_exclusive_group(); modes.add_argument('--quick',action='store_true',help='Managed build, contracts, all 44 historical MONTHLY configurations, and 15 ordinary MONTHLY projects; annual hourly replay added for PRs affecting shared dispatch'); modes.add_argument('--full',action='store_true',help='Full defined managed qualification (default)'); P.add_argument('--list',action='store_true',help='List qualification suites without building'); P.add_argument('--restore-legacy',type=pathlib.Path,help='Restore exact D2 tree into a new external directory'); P.add_argument('--verify-legacy',action='store_true',help='Verify archived D2 tree'); P.add_argument('--managed-build-marker',type=pathlib.Path,help=argparse.SUPPRESS); args=P.parse_args()
if args.restore_legacy or args.verify_legacy:
 cmd=[sys.executable,C/'restore_legacy.py']+(['--restore',args.restore_legacy] if args.restore_legacy else []);sys.exit(subprocess.run([str(x) for x in cmd]).returncode)
if args.list:
 cat=json.loads((C/'suite-catalog.json').read_text(encoding='utf-8'));cat['frozenInputs']=len(cat['frozenInputs']);print(json.dumps(cat,indent=2));sys.exit(0)
if args.managed_build_marker:args.managed_build_marker.unlink(missing_ok=True)
OUT=ROOT/'runs'/'validation'/datetime.datetime.now(datetime.timezone.utc).strftime('%Y%m%dT%H%M%S_%fZ'); OUT.mkdir(parents=True,exist_ok=False)
summary={'validationFormat':'EPB-SUITES-1','status':'RUNNING','scope':'quick' if args.quick else 'full','nativeRhino':'NOT_RUN','newStatutoryMultiAhuAdmission':False,'stages':{}}
def save(): (OUT/'SUMMARY.json').write_text(json.dumps(summary,indent=2)+'\n',encoding='utf-8')
def evidence():
 with zipfile.ZipFile(OUT/'EVIDENCE.zip','w',zipfile.ZIP_DEFLATED,compresslevel=6) as z:
  for p in sorted(OUT.rglob('*')):
   if not p.is_file():continue
   rel=p.relative_to(OUT); n=p.name
   if rel.parts[0]=='build':continue
   if n=='SUMMARY.json' or n.endswith('.log') or n in ('independent-audit.json','hourly-comparison.json','managed-comparison.json','44-case-component-chain.csv','44-case-national.json','44-case-route-census.json','44-case-failure-matrix.json','44-case-physical.json','targeted-final.json','owner-handoff.json','native-reference-mixed.json','blind-generalization.json'):
    z.write(p,rel.as_posix())
def require(c,msg):
 if not c:raise RuntimeError(msg)
def read(p):return json.loads(p.read_text(encoding='utf-8-sig'))
def digest(b):return hashlib.sha256(b).hexdigest()
def stage(k,**kw):summary['stages'][k]={'status':'PASS',**kw};save();print('PASS',k,kw,flush=True)
def run(name,argv,env=None):
 print('RUN',name,flush=True); log=OUT/(name+'.log');log.parent.mkdir(parents=True,exist_ok=True)
 with log.open('wb') as f: r=subprocess.run([str(x) for x in argv],cwd=ROOT,env=env,stdout=f,stderr=subprocess.STDOUT)
 t=log.read_text(encoding='utf-8',errors='replace');require(r.returncode==0,f'{name} failed ({r.returncode}); see {log}');return t
R=ROOT/'src/IVANCALC.Eaw.Grasshopper/bin/amd64/Release/net8.0'
def build(proj,name,dll,refs=True):
 target=OUT/'build'/name; target.mkdir(parents=True,exist_ok=True)
 flags=[f'-p:ReferenceRoot={R}'] if refs else []
 run(name+'-build',[D,'build',proj,'-c','Release','-o',target,'-p:UseSharedCompilation=false',*flags]); p=target/dll;require(p.is_file(),f'No test assembly: {p}')
 if refs:
  for f in R.glob('*.dll'):shutil.copyfile(f,target/f.name)
 return p
try:
 save()
 manifest=read(ROOT/'PACKAGE_MANIFEST.json')
 for row in manifest['files']:
  p=ROOT/row['path']; require(p.is_file() and digest(p.read_bytes())==row['sha256'],'Package input mismatch: '+row['path'])
 integrity=json.loads(run('package-verify',[sys.executable,ROOT/'build/package.py']))
 require(integrity['status']=='PASS_PACKAGE_INTEGRITY' and integrity['manifest_verified']==len(manifest['files']) and integrity['productVersion']==manifest['productVersion'],'Release roster gate failed')
 stage('package_integrity',files=len(manifest['files']),nativeInputs=integrity['native_source_lock_verified'],exactRoster=True,manifestSha256=digest((ROOT/'PACKAGE_MANIFEST.json').read_bytes()))
 catalog=read(C/'suite-catalog.json')
 for row in catalog['frozenInputs']:
  p=ROOT/row['path'];require(p.is_file() and digest(p.read_bytes())==row['sha256'],'Frozen input mismatch: '+row['path'])
 stage('frozen_inputs',files=len(catalog['frozenInputs']))
 t=run('managed-build',[sys.executable,ROOT/'build/managed.py']); require((R/'IVANCALC.Eaw.Grasshopper.dll').is_file(),'Managed build output missing'); meta=json.loads(t.strip().splitlines()[-1]); require(meta['status']=='PASS' and meta['productVersion']==manifest['productVersion'] and meta['assemblies']>=1 and meta['negative_checks']==3,'Release metadata gate failed'); stage('managed_build',productVersion=meta['productVersion'],assemblies=meta['assemblies'],negativeVersionChecks=meta['negative_checks'])
 if args.managed_build_marker:args.managed_build_marker.write_text('PASS_MANAGED_BUILD\n',encoding='utf-8')
 campaign=AttemptRunner(summary,save)
 fixture=V/'stage_j_two_zone_frozen_network.json'
 def probe_ordinary_route():
  route=build(S/'route/RouteChecks.csproj','ordinary-route','RouteChecks.dll'); rr=json.loads(run('ordinary-route',[D,route]));require(rr['status']=='PASS' and rr['checks']==54 and rr['routeCases']==10 and rr['disabledRoutes']==5 and rr['epwFailure'],'Ordinary route test changed');stage('ordinary_route',checks=rr['checks'],routeCases=rr['routeCases'],disabledRoutes=rr['disabledRoutes'],epwFailure=rr['epwFailure'])
 campaign.execute("ordinary-route",probe_ordinary_route)
 def probe_wire_compatibility():
  wire=build(ROOT/'tools/clean_b/WireCompatibility/WireCompatibility.csproj','wire-compatibility','WireCompatibility.dll'); w=json.loads(run('wire-compatibility',[D,wire,wire.parent]));require(w['status']=='PASS' and w['properties']==167 and w['checks']==396,'Wire compatibility check changed');stage('wire_compatibility',checks=w['checks'],properties=w['properties'])
 campaign.execute("wire-compatibility",probe_wire_compatibility)
 def probe_diagnostic_registry():
  registry=build(ROOT/'tools/clean_d/DiagnosticRegistryChecks/DiagnosticRegistryChecks.csproj','diagnostic-registry','DiagnosticRegistryChecks.dll'); dr=json.loads(run('diagnostic-registry',[D,registry,ROOT/'audit/clean_d/diagnostic-map.json',ROOT/'audit/clean_d/migration.json']));require(dr['status']=='PASS' and dr['codes']==309 and dr['checks']==2227 and dr['uiChecks']==57,'Diagnostic registry check changed');stage('diagnostic_registry',codes=dr['codes'],checks=dr['checks'],uiKeys=dr['uiChecks'])
 campaign.execute("diagnostic-registry",probe_diagnostic_registry)
 def probe_ahu_checks():
  checks=build(S/'ahu/Checks.csproj','ahu-checks','Checks.dll')
  t=run('ahu-checks',[D,checks,fixture]);require('SUMMARY 58/58 PASS' in t,'AHU checks count changed');stage('ahu_checks',passed=58)
 campaign.execute("ahu-checks",probe_ahu_checks)
 def probe_native_syntax():
  syntax=build(S/'native-syntax/Syntax.csproj','native-syntax','Syntax.dll',False)
  files=['Components/Systems/Ahu/AhuWorkspaceDialog','Components/Systems/PhysicalInventoryDialog','Components/Systems/Ahu/ProfileSourcesDialog','Components/Systems/ZoneManagerAndAssignmentComponents','Runtime/Ventilation/Ahu/AhuWorkspace']
  t=run('native-syntax',[D,syntax,*[ROOT/'src/IVANCALC.Eaw.Grasshopper'/(x+'.cs') for x in files]]);require(t.count('PASS native-branch syntax')==5,'Native syntax count changed');stage('native_source_syntax',passed=5)
 campaign.execute("native-syntax",probe_native_syntax)
 def probe_rebind():
  global replay,fixture
  replay=build(S/'hourly/Replay.csproj','public','Replay.dll')
  t=run('rebind-probe',[D,replay,fixture,OUT,'--rebind-probe']);require('REBIND PROBE PASS 32/32' in t,'Rebind check count changed');stage('rebind',passed=32,new_since_hf3=12)
 campaign.execute("rebind",probe_rebind)
 def probe_thermal_balance():
  t=run('thermal-balance-probe',[D,replay,fixture,OUT,'--thermal-balance-probe'])
  require('THERMAL BALANCE PROBE PASS 2/2' in t and 'PASS common storage first law: interval and aggregate parity' in t and 'PASS common storage service partition rejects duplicate, negative and nonfinite energy' in t,'Common thermal balance qualification failed')
  stage('common_thermal_balance',passed=2)
 campaign.execute("common-thermal-balance",probe_thermal_balance,("rebind",))
 def probe_independent_rebind():
  t=run('independent-rebind-probe',[D,replay,fixture,OUT,'--independent-rebind-probe']);require('ALPHA45 INDEPENDENT REBIND PASS 16/16' in t,'Independent source rebind regression');stage('independent_rebind',passed=16,ordinaryCalculateIntegrated=False)
 campaign.execute("independent-rebind",probe_independent_rebind,("rebind",))
 def probe_monthly_requests():
  req=build(S/'monthly-requests/Requests.Tests.csproj','monthly-requests','Requests.Tests.dll')
  t=run('monthly-requests',[D,req])
  # Register independent assertion groups. Adding a group must not change
  # the historical request/graph qualification counts or hide missing checks.
  sections=(('RESULT',35,'monthly_request_module'),
            ('GENERATOR INLETS',10,'monthly_generator_inlets'),
            ('GRAPH BINDING',15,'monthly_graph_binding'),
            ('GENERATOR DISPATCH',19,'monthly_generator_dispatch'),
            ('CANONICAL DISPATCH',17,'canonical_generator_dispatch'))
  lines=t.splitlines();cursor=0
  for label,count,key in sections:
   marker=f'{label} {count}/{count} PASS'
   matches=[i for i,line in enumerate(lines) if line==marker]
   require(len(matches)==1 and matches[0]>=cursor,f'{label}: missing, duplicate or out-of-order qualification summary')
   end=matches[0]
   require(sum(line.startswith('PASS ') for line in lines[cursor:end])==count,f'{label}: assertion count differs from registered checks')
   cursor=end+1
   stage(key,passed=count,scope='operator')
  require(not any(line.startswith('PASS ') for line in lines[cursor:]),'Unregistered monthly request assertions after final summary')
 campaign.execute("monthly-requests",probe_monthly_requests)
 def probe_owner_handoff():
  global owner
  owner=build(S/'ahu-monthly-handoff/Replay.csproj','ahu-monthly-handoff','Replay.dll');ownerout=OUT/'ahu-monthly-handoff';ownerout.mkdir()
  t=run('ahu-monthly-handoff',[D,owner,fixture,ownerout,'--matrix','--fan-coils','--manager-probe','--dhw','--normative-cav','--hf10-dry','--hf10-authoring','--hf10-authoring-run','--hf12-native-only'])
  require('OWNER HANDOFF PASS 20/20' in t and 'HF12 NATIVE ONLY COMPLETE' in t,'Owner handoff regression failed')
  require((ownerout/'native-reference-mixed.json').read_bytes()==(C/'qualification/alpha45/archived-mixed-h5057-receipt.json').read_bytes(),'Mixed H5057 diagnostic baseline changed')
  stage('ahu_monthly_handoff',checks=20,prior_mixed_receipt_byte_exact=True,ordinaryCalculateIntegrated=False,statutoryAdmission=False)
 campaign.execute("owner-handoff",probe_owner_handoff)
 def probe_independent_graph():
  graphout=OUT/'independent-graph';graphout.mkdir()
  t=run('independent-graph',[D,owner,fixture,graphout,'--matrix','--fan-coils','--manager-probe','--normative-cav','--hf10-dry','--independent-graph-probe'])
  require('INDEPENDENT GRAPH PASS 25/25' in t,'Independent source graph regression');stage('independent_source_graph',checks=25,topologies=3,ordinaryCalculateIntegrated=False,statutoryAdmission=False)
 campaign.execute("independent-graph",probe_independent_graph,("owner-handoff",))
 def probe_ordinary_monthly():
  clean=build(S/'ordinary-monthly/CleanProjectChecks.csproj','ordinary-monthly','CleanProjectChecks.dll');cleanout=OUT/'ordinary-monthly';cleanout.mkdir()
  disabled=run('ordinary-monthly',[D,clean,cleanout/'clean-final.json',cleanout/'targeted-final.json']);require(disabled.count('D2 RUN_DISABLED PASS ')==15,'Run=false component check count changed');stage('ordinary_run_disabled',projects=15);a=read(BASE/'clean-final.json');b=read(cleanout/'clean-final.json');t=read(cleanout/'targeted-final.json');frozen=read(cleanout/'comparison-final.json')
  delta=list(differences(a,frozen)); blocking=[row for row in delta if is_blocking(row)]
  (cleanout/'frozen-comparison.json').write_text(json.dumps({'exact':not delta,'engineeringEquivalent':not blocking,'differences':delta},indent=2,allow_nan=False)+'\n')
  require(not blocking and len(b)==len(a)==15 and t['Count']==157,'Frozen MONTHLY scientific comparison failed')
  require(all(f'{n} zones rejected shared network reports first boundary predicate and stays held' in t['Assertions'] for n in (2,9)),
          'HF2.4 shared district negative controls missing')
  changed=[(x['n'],x['profile']) for x,y in zip(b,a) if x!=y]
  requiring_ledger=[(x['n'],x['profile']) for x,y in zip(b,a)
                    if any(map(is_blocking,differences(y,x)))]
  require(all(x['AllSix'] and x['States']==6 and
          {k:v for k,v in x.items() if k not in ('Diagnostics','Energy')}=={k:v for k,v in y.items() if k not in ('Diagnostics','Energy')}
          for x,y in zip(b,a)) and all(f'INDEPENDENT_REPLAY {n} {profile} ' in disabled for n,profile in requiring_ledger),
          'Ordinary outputs changed without independent monthly ledger verification')
  stage('ordinary_monthly',projects=15,states=sum(x['States'] for x in b),targeted=t['Count'],
        historicalExact=len(frozen),ordinaryDifferences=changed)
  pv=run('ordinary-monthly-shared-district-pv',[D,clean,'--five-zone-district','--district-pv'])
  require('HF3 PASS Installed PV posts once per installed-plant state' in pv,'Shared district and PV routing regression failed')
  stage('ordinary_monthly_shared_district_pv',states=6,monthlyCarrierChecks=72)
  for case in ('office','usage-override'):
   result=run('ordinary-monthly-shared-district-'+case,[D,clean,'--five-zone-district','--district-pv','--'+case])
   require('HF3 PASS Installed PV posts once per installed-plant state' in result,
           'Shared district profile routing regression failed: '+case)
   stage('ordinary_monthly_shared_district_'+case.replace('-','_'),states=6,monthlyCarrierChecks=72)
  def actual_ledger(log):
   return next(json.loads(line) for line in log.splitlines() if line.startswith('{"Scenario":0,"HEB":'))
  baseline=actual_ledger(pv)
  for case,service in (('individual-gain','HEB'),('individual-cooling','KEB'),('individual-ventilation','HEB')):
   result=run('ordinary-monthly-shared-district-'+case,[D,clean,'--five-zone-district','--district-pv','--'+case])
   require('HF3 PASS Installed PV posts once per installed-plant state' in result and
           any(abs(x-y)>1e-6 for x,y in zip(actual_ledger(result)[service],baseline[service])),
           'Individual zone override failed to change its ordinary Calculate ledger: '+case)
   stage('ordinary_monthly_shared_district_'+case.replace('-','_'),states=6,monthlyCarrierChecks=72)
  hold=run('ordinary-monthly-shared-district-individual-circuit-hold',[D,clean,'--five-zone-district','--district-pv','--individual-circuit-hold'])
  require('HF3 PASS Different zone setpoints hold shared district publication' in hold,
          'Shared district published without common operating authority')
 campaign.execute("ordinary-monthly",probe_ordinary_monthly)
 def probe_blind_generalization():
  suite=build(S/'blind-generalization/BlindGeneralization.csproj','blind-generalization','BlindGeneralization.dll')
  dest=OUT/'blind-generalization'
  run('blind-generalization',[D,suite,dest])
  report=read(dest/'blind-generalization.json')
  cases=report['Configurations']
  published=sum(s['Energy'] is not None for c in cases for s in c['States'])
  require(len(cases)==32 and not report['Failures'],'Blind building qualification failed')
  stage('blind_generalization',configurations=len(cases),requested=len(cases)*6,published=published,
        rejectedOrHeld=len(cases)*6-published,checks=report['Checks'],maxEnergyResidualKwh=report['MaxEnergyResidualKwh'])
 campaign.execute("blind-generalization",probe_blind_generalization)
 def probe_equipment_build():
  global ui_assembly
  ui_proj=ROOT/'tests/IVANCALC.Eaw.Grasshopper.REF7F.Tests/IVANCALC.Eaw.Grasshopper.REF7F.Tests.csproj'
  run('equipment-ui-build',[D,'build',ui_proj,'-c','Release','-p:Platform=amd64','-p:UseGrasshopperStubs=true','-p:UseSharedCompilation=false','-m:2'])
  ui_assembly=ui_proj.parent/'bin/amd64/Release/net8.0/IVANCALC.Eaw.Grasshopper.REF7F.Tests.dll'
  require(ui_assembly.is_file(),'Equipment UI test assembly missing')
 campaign.execute("equipment-build",probe_equipment_build)
 def probe_equipment_properties():
  require('REF14D PROPERTIES 40/40 PASS' in run('equipment-properties',[D,ui_assembly,'--ref14d-properties']),'Equipment property tests changed');stage('equipment_properties',passed=40)
 campaign.execute("equipment-properties",probe_equipment_properties,("equipment-build",))
 def probe_equipment_interface():
  require('REF14E INTERFACE 28/28 PASS' in run('equipment-interface',[D,ui_assembly,'--ref14e-interface']),'Equipment interface tests changed');stage('equipment_interface',passed=28)
 campaign.execute("equipment-interface",probe_equipment_interface,("equipment-build",))
 E=OUT/'monthly-replay';E.mkdir()
 def replay_group(group):
  target=E/group;target.mkdir()
  assembly=build(S/'monthly'/group/'Replay.csproj','replay-'+group,'Replay.dll')
  flags=['--table42-physical','--major-renovation','--declared-nat','--historical-zero-opaque'] if group=='nwg' else []
  t=run('monthly-replay/'+group+'-run',[D,assembly,ROOT,target,*flags])
  for line in t.splitlines():
   if 'Physical check failed' in line or 'Exception:' in line or 'FAIL ' in line:print('Replay detail',group,line[:600],flush=True)
  if group=='guards':require('SUMMARY 24/24 PASS' in t,'Guard count changed');stage('guards',passed=24)
 for group in ('conventional','local','nwg','guards'):
  campaign.execute('monthly-'+group,lambda group=group:replay_group(group))
 def compare_monthly():
  try:
   run('monthly-compare',[sys.executable,S/'monthly/compare.py',BASE/'replay',E,'--output',OUT/'monthly-comparison'])
  except Exception:
   print('Comparison detail', (OUT/'monthly-compare.log').read_text(errors='replace')[-1800:],flush=True)
   matrix=OUT/'monthly-comparison/44-case-failure-matrix.json'
   if matrix.exists():
    for item in read(matrix)['findings'][:16]:print('Comparison finding',str(item)[:500],flush=True)
   raise
  m=read(OUT/'monthly-comparison/managed-comparison.json');stage('monthly_historical',**m)
  physical=read(OUT/'monthly-comparison/44-case-physical.json')
  require(len(physical)==44 and len({(r['group'],r['configuration']) for r in physical})==44 and
          all(r['states']==6 and not r['WasCacheHit'] and not r['CatalogueInput'] for r in physical),
          'Physical Calculate evidence must contain 44 unique cold six-state results')
  census=read(OUT/'monthly-comparison/44-case-route-census.json')
  require(census['configuration_count']==44 and census['published_states']==264,'Ordinary monthly route census incomplete')
  national=read(OUT/'monthly-comparison/44-case-national.json')
  require(national['summary']==census['national'] and len(national['cases'])==44 and
          national['summary']['ordinary_calculate_models']==44 and national['summary']['requested']==264,'National monthly execution evidence incomplete')
  observed=census['ordinary_inlet_cases']
  require(census['historical_inlet_cases']==len(physical) and all(len(r['FinalServiceGraph']['ConnectedInlets'])==1 for r in physical),
          'Each historical replay must supply the actual post-recovery inlet dispatch once')
  require(census['ordinary_routes']=={'Native':44} and all(
          len(r['FinalServiceGraph']['NationalInlets'])==r['National']['OrdinaryInlets']<=1 and
          (not r['National']['AllSixPublished'] or r['National']['OrdinaryInlets']==1) for r in physical),
          'Ordinary Calculate returned a historical provider or lost a published generator dispatch')
  require(national['summary']['installed_coupled_states']+national['summary']['state_first_coupled_recovery_states']==national['summary']['published'] and
          national['summary']['max_service_residual_kwh']<=1e-6 and national['summary']['max_recovery_residual_kwh']<=1e-6,
          'Each national energy state must have one converged thermal service owner')
  require(national['summary']['fully_published_models']>=37 and national['summary']['published']+national['summary']['held_states']==264,
          'Partial states cannot replace a complete six-state model')
  require(national['summary']['water_prebalances']==44 and national['summary']['local_water_conversions']>=6,
          'Each model needs a water prebalance and independent indoor cylinders must convert before heating admission')
  require(national['summary']['published']>=226,'National execution regressed below the verified 226-state baseline')
  require(national['summary']['state_first_heating_states']>=56,'State-first reference heating regressed below qualified 56-state baseline')
  require(national['summary']['state_first_natural_air_states']>=24,'Independent natural reference air regressed below qualified 24-state baseline')
  require(national['summary']['state_first_coupled_recovery_states']==national['summary']['state_first_heating_states'],'Each published state-first reference must converge its own physical recovery and demand')
  require(national['summary']['state_first_physical_auxiliary_authority_states']>=50,'Physical auxiliary attribute authority regressed below qualified 50-state baseline')
  require(national['summary']['state_first_cooling_states']>=4 and national['summary']['state_first_absorption_states']>=2 and any(
          sum(s['StateFirstCooling'] and len(s['IndependentCoolingKwh'])==12 and sum(s['IndependentCoolingKwh'])>0
              for s in r['States'])==2 for r in national['cases']),
          'Independent reference cooling requires both monthly climate ledgers')
  require(national['summary']['independent_water_dispatch_models']>=8,'Independent electric water conversion must retain every connected local heater and HP')
  require(national['summary']['local_distribution_parity']>=16,'Local heating and water distribution regression')
  require(national['summary']['energy_parity']>=6,'National energy parity regressed below the verified six-state baseline')
  require(national['summary']['monthly_service_comparisons']==national['summary']['published'],'Every published state requires monthly service and carrier discrepancy evidence')
  require(national['summary']['thermal_stage_evidence_states']==national['summary']['published'] and
          national['summary']['native_thermal_stage_rows']>0 and national['summary']['mean_unit_graph_states']>0,
          'Every published state requires thermal component evidence and live Annex D inlet aggregation')
  require(national['summary']['monthly_service_parity']>=4,'Monthly carrier parity regressed below verified baseline')
  require(national['summary']['generator_settlement_metric_states']==national['summary']['published'],
          'Generator service metrics must reconcile to all settled carrier imports')
  require(national['summary']['physical_nwg_reference_cooling_states']>=12,'NWG reference states must independently evaluate physical cooling instead of residential HWB cooling')
  require(national['summary']['conditional_site_actual_cooling_states']>=2,'No positive conditional physical site cooling for the zero-period demand conflict')
  require(len(national['summary']['independent_water_heating_technologies'])>=2,'Independent water conversion must execute across distinct heating technologies')
  summary['stages']['canonical_generator_dispatch'].update(
      ordinaryCalculateIntegrated=observed==len(physical) and census['ordinary_routes']=={'Native':44},
      ordinaryNativeRoutes=census['ordinary_routes']['Native'],allInletsExecuted=observed==len(physical),ordinaryInletCases=observed,
      ordinaryInletFamilies=census['ordinary_inlet_families'],ordinaryModelCount=len(physical))
  summary['nationalMonthly']=national['summary']
  save()
  print('NATIONAL MONTHLY',national['summary'],flush=True)
  divergence=read(OUT/'monthly-comparison/44-case-first-divergence.json')
  print('FIRST OBSERVED THERMAL DIVERGENCE',divergence['counts'],flush=True)
  print('USEFUL HEATING FIRST DIFFERENCE GROUPS',divergence['useful_heating_delta_groups'],flush=True)
  for row in divergence['states']:
   if not row['published'] or not row['monthly_parity'] or not row['annual_parity']:
    print('FIRST DIVERGENCE STATE',json.dumps(row,sort_keys=True,allow_nan=False),flush=True)
  stage('monthly_route_census',configurations=census['configuration_count'],published_states=census['published_states'],
        dispatch_paths=census['bound_dispatch_paths'],valid_graphs=census['valid_final_graph_projections'],
        complete_dhw=census['cases_with_complete_dhw_service_paths'],shared_dhw=census['cases_with_shared_heating_dhw_generator'],
        unconnected=census['cases_with_unconnected_generator_outputs'],
        source_closed_states=census['source_closed_states'],routes=census['routes'],canonical_qualification=census['canonical_qualification'])
 campaign.execute('monthly-comparison',compare_monthly)
 # Pull requests changing the cross-method dispatch contract exercise the
 # annual fixture even when the remaining CI checks use the quick scope.
 base=os.environ.get('EPB_PR_BASE')
 hourly_sources=('HydronicCooling.cs','DirectCooling.cs','SharedCooling.cs','VentilationSourceBinding.cs','AhuOnlyCoolingBinding.cs','AhuSourceRegistry.cs',
                 'ZoneAssignmentRuntime.cs','HourlyHeatingCircuitResolver.cs','HourlyStorageResolver.cs',
                 'H5056ResolvedHeatingEquipment.cs','H5056FullSystemCalculator.cs','GeneratorCapacityEnvelopeResolver.cs',
                 'HourlyHeatGenerationDispatcher.cs','HourlyHeatingCircuitRuntime.cs','GeneratorHourlyDispatcher.cs',
                 'UniversalGenerationRuntime.cs','EawGeneratorDispatch.cs','CanonicalEquipment.cs','HourlySystemOwnershipAdapter.cs',
                 'EawContractValues.cs','PhysicalDeviceEnergyMonthlyProjector.cs','EawThermalServiceBalance.cs','CoupledStorageResearchHour.cs','UnifiedStorageLedgerRuntime.cs','EawUnifiedStoragePhysicalEvidence.cs','H5056SharedStorageGeneratorConversion.cs')
 changed=subprocess.check_output(['git','diff','--name-only',base,'HEAD'],cwd=ROOT,text=True).splitlines() if args.quick and base else []
 if not args.quick or any(n.endswith(hourly_sources) or n.startswith('validation/suites/hourly/') for n in changed):
  def probe_hourly():
   env=dict(os.environ,REF18E_HF4_HF2_FIXED_EPW='1'); expected=read(C/'hourly-baseline.json'); checks=[]; audits=[]
   for mode,flag,count in [('baseline',[],92),('variable',['--variable-branches'],95),('three',['--three-owners'],93)]:
    dest=OUT/('public-'+mode);dest.mkdir();t=run('hourly-'+mode,[D,replay,fixture,dest,'--matrix','--fan-coils','--manager-probe','--warm','--component',*flag],env);require(f'MANAGER PROBE PASS {count}/{count}' in t,'HOURLY check count changed')
    require('ENERGY_SERIES_MATCH ' in t,'Missing hourly output reconciliation')
    report=run('hourly-audit-'+mode,[sys.executable,S/'hourly/verify-balances.py',dest,'gas']);audit=json.loads(report);(dest/'independent-audit.json').write_text(json.dumps(audit,indent=2)+'\n');require(audit['status']=='PASS_EXPORTED_PUBLIC_PHYSICAL_BALANCES','Physical audit failed');audits.append(audit)
    for n,h in expected.items():
     if not n.startswith('public-'+mode+'/'):continue
     raw=(OUT/n).read_bytes();exact=digest(raw)==h['sha256'];norm=digest(raw.replace(b'\r\n',b'\n'))==h['normalizedNewlineSha256'];checks.append({'file':n,'byteExact':exact,'newlineNormalizedExact':norm,'referenceStatus':'ARCHIVAL_HASH_MATCH' if exact or norm else 'REFERENCE_UNAVAILABLE'})
    stage('hourly_'+mode,passed=count,monthly_vectors=audit['monthly_vectors'],device_receipts=audit['device_receipts'])
   require(len(checks)==15,'HOURLY comparison roster mismatch');(OUT/'hourly-comparison.json').write_text(json.dumps(checks,indent=2)+'\n');stage('hourly_reference',exports=15,reference_unavailable=sum(x['referenceStatus']=='REFERENCE_UNAVAILABLE' for x in checks),byte_exact=sum(x['byteExact'] for x in checks),newline_normalized_exact=sum(x['newlineNormalizedExact'] for x in checks),monthly_vectors=sum(x['monthly_vectors'] for x in audits),device_receipts=sum(x['device_receipts'] for x in audits))
  campaign.execute('hourly',probe_hourly,('rebind',))
 campaign.require_success()
 summary['status']='PASS_MANAGED';save();evidence();print('PASS_MANAGED:',OUT/'SUMMARY.json',flush=True)
except Exception as e:
 summary['status']='FAIL';summary['error']=str(e);save();evidence();print('FAIL:',e,'\nSee',OUT,flush=True);sys.exit(1)
