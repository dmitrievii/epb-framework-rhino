# Run from Rhino 8 ScriptEditor (Python 3) AFTER restarting Rhino and opening Grasshopper.
# No geometry generation, no annual simulation, no changes to the document.
import os, json, hashlib, traceback, datetime
import System, Rhino, Grasshopper
import rhinoscriptsyntax as rs

def sha(path):
    h=hashlib.sha256()
    with open(path,'rb') as f:
        for block in iter(lambda:f.read(1024*1024),b''): h.update(block)
    return h.hexdigest()

def require(ok,message):
    if not ok: raise RuntimeError(message)

result={'stage':'WP23_R7H6_E5B3','status':'FAIL','scope':'Native Rhino host discovery and selected constructor/registry checks; no physical simulation or Building Creator geometry test.'}
try:
    root=os.path.abspath(os.path.join(os.path.dirname(__file__),'..','..')) if '__file__' in globals() else ''
    lock=os.path.join(root,'specification','phase7_23','wp23_r7h6e5b3_authoring_source_lock.json')
    if not os.path.isfile(lock): lock=rs.OpenFileName('Select the reviewed E5B3 source-lock JSON from the E5B3 source folder','JSON (*.json)|*.json||')
    require(lock and sha(lock)=='9fc2f620c4400ed72cf226155c0bbe1318e289d3db7f41824c5369816ce81979','Incorrect E5B3 source lock')
    with open(lock,'r') as f: expected=json.load(f)['concreteComponentTypes']
    expected=set(n.replace('ZoneGeneratorWorkflowStubComponent','ZoneGeneratorComponent') for n in expected)
    loaded=list(System.AppDomain.CurrentDomain.GetAssemblies())
    matches=[a for a in loaded if str(a.GetName().Name)=='IVANCALC.Eaw.Grasshopper']
    require(len(matches)==1,'Expected exactly one loaded IVANCALC.Eaw.Grasshopper assembly; inspect Grasshopper loading errors or duplicate copies')
    asm=matches[0];location=str(asm.Location);result.update({'rhino_version':str(Rhino.RhinoApp.Version),'runtime_version':str(System.Environment.Version),'assembly':str(asm.FullName),'assembly_path':location})
    require(System.Environment.Version.Major>=8,'Rhino must run on .NET 8 or later')
    installed=os.path.join(os.environ['APPDATA'],'Grasshopper','Libraries','IVANCALC.Eaw','IVANCALC.Eaw.gha')
    libraries=os.path.dirname(os.path.dirname(installed))
    result['canonical_installation_path']=installed
    result['canonical_installation_exists']=os.path.isfile(installed)
    result['loaded_file_exists']=bool(location and os.path.isfile(location))
    import re
    flat_pattern=re.compile(r'^IVANCALC\.Eaw(?:[-.].*)?\.gha$',re.I)
    result['flat_eaw_candidates']=sorted(os.path.join(libraries,n) for n in os.listdir(libraries)
        if flat_pattern.fullmatch(n) and os.path.isfile(os.path.join(libraries,n)))
    result['canonical_receipt_exists']=os.path.isfile(installed+'.build-perf.json')
    result['canonical_checksum_exists']=os.path.isfile(installed+'.sha256')
    if result['loaded_file_exists']: result['loaded_sha256']=sha(location)
    if result['canonical_installation_exists']: result['installed_sha256']=sha(installed)
    require(result['canonical_installation_exists'],'Canonical E5B3 installation absent; close Rhino and run install.bat')
    require(result['loaded_file_exists'],'Loaded assembly file unavailable')
    require(os.path.samefile(installed,location),'Rhino loaded a noncanonical EAW copy; close Rhino and run HF3 install.bat')
    require(not result['flat_eaw_candidates'],'Flat EAW GHA copies remain; close Rhino and run HF3 install.bat')
    require(result['canonical_receipt_exists'] and result['canonical_checksum_exists'],'Canonical installation evidence missing')
    digest=result['installed_sha256']
    with open(installed+'.sha256','r',encoding='utf-8-sig') as f:
        require(f.read().strip().lower()==digest,'Canonical checksum sidecar mismatch')
    with open(installed+'.build-perf.json','r',encoding='utf-8-sig') as f: receipt=json.load(f)
    require(receipt.get('stage')=='WP23_R7H6_E5B3' and receipt.get('sourceSha256')=='4760234f404f8df127373a28564ec075d7a5f4bcc3bddf2648163de3346345ad' and receipt.get('candidateStatus')=='BUILD_AND_HEADLESS_GATE_PASS' and receipt.get('sha256')==digest==result['loaded_sha256'],'Loaded bytes differ from gated E5B3 candidate')
    gh=[a for a in loaded if str(a.GetName().Name)=='Grasshopper'];require(len(gh)==1,'Grasshopper assembly identity ambiguous')
    base=gh[0].GetType('Grasshopper.Kernel.GH_Component',True)
    types=list(asm.GetTypes());actual=set(str(t.FullName) for t in types if not t.IsAbstract and base.IsAssignableFrom(t))
    result.update({'expected_components':len(expected),'actual_components':len(actual),'missing':sorted(expected-actual),'unexpected':sorted(actual-expected)})
    require(actual==expected,'Native component census mismatch')
    refs=[str(a.FullName) for a in asm.GetReferencedAssemblies()];result['direct_references']=refs
    require(not any(x.startswith('IVANCALC.') for x in refs),'External IVANCALC dependency in monolith')
    result['loaded_host_assemblies']=[{'identity':str(a.FullName),'path':str(a.Location) if not a.IsDynamic else ''} for a in loaded if str(a.GetName().Name) in ('RhinoCommon','Grasshopper','GH_IO','Eto','Eto.Wpf')]
    result['other_loaded_ivancalc_assemblies']=[str(a.FullName) for a in loaded if str(a.GetName().Name).startswith('IVANCALC.') and a!=asm]
    priority=System.Activator.CreateInstance(asm.GetType('IVANCALC.Eaw.Grasshopper.Assembly.EawAssemblyPriority',True))
    result['priority_load']=str(priority.PriorityLoad());require(result['priority_load']=='Proceed','PriorityLoad rejected candidate')
    result['selected_components']=[]
    for name in ('ZoneManagerComponent','ZoneGeneratorComponent','StageCEpbModelComponent','EawCalculateCompleteComponent','EawResultExportV3Component'):
        t=asm.GetType('IVANCALC.Eaw.Grasshopper.Components.'+name,True);c=System.Activator.CreateInstance(t)
        proxy=Grasshopper.Instances.ComponentServer.EmitObjectProxy(c.ComponentGuid)
        row={'type':name,'guid':str(c.ComponentGuid),'registered':proxy is not None,'exposure':str(c.Exposure)};result['selected_components'].append(row)
        require(row['registered'],'Component proxy not registered: '+name)
    require(len({x['guid'] for x in result['selected_components']})==len(result['selected_components']),'Duplicate GUID among selected components')
    result['status']='PASS'
except Exception:
    result['exception']=traceback.format_exc()
finally:
    desktop=str(System.Environment.GetFolderPath(System.Environment.SpecialFolder.DesktopDirectory))
    out=os.path.join(desktop,'E5B3_NATIVE_LOAD_'+datetime.datetime.now().strftime('%Y%m%d_%H%M%S')+'.json')
    with open(out,'w',encoding='utf-8') as f: json.dump(result,f,indent=2)
    print('E5B3 native host check: '+result['status']+'\n'+out)
