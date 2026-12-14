"""Rhino 8 Python 3 (ScriptEditor). Run on a populated TEST COPY after UI edits.
Inspect actual installed assembly and five persisted AHU declarations, save a separate
GH archive and extract it to a new document. Never overwrite the active project.
No simulated UI action or new solver admission; manual UI and Calculate still required.
"""
import os, json, hashlib, datetime, traceback, shutil
import System, Rhino, Grasshopper
from System.Reflection import BindingFlags, AssemblyInformationalVersionAttribute
from GH_IO.Serialization import GH_Archive
from Grasshopper.Kernel import GH_Document
BASE=os.path.dirname(os.path.abspath(__file__))
BUILD=os.path.abspath(os.path.join(BASE,'..','..','build','native'))
with open(os.path.join(BUILD,'source-lock.json'),encoding='utf-8-sig') as f: release=json.load(f)
VERSION=release['productVersion']
STAGE='EPB-'+VERSION
OUT=os.path.join(str(System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments)),'IVANCALC_'+STAGE,datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f'))
FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public
FIELDS=('Ahus','Networks','Co2','Profiles','Environment')
def require(condition,message):
    if not condition: raise RuntimeError(message)
def sha(path):
    h=hashlib.sha256()
    with open(path,'rb') as f:
        for b in iter(lambda:f.read(1024*1024),b''): h.update(b)
    return h.hexdigest()
def read(path):
    with open(path,encoding='utf-8-sig') as f:return json.load(f)
def write(path,value):
    with open(path,'w',encoding='utf-8') as f:json.dump(value,f,indent=2,sort_keys=True,allow_nan=False)
def snapshot(doc):
    result={}
    for component in doc.Objects:
        if str(component.GetType().FullName)!='IVANCALC.Eaw.Grasshopper.Components.ZoneManagerComponent':continue
        method=component.GetType().GetMethod('ReadAhuInventory',FLAGS)
        require(method is not None,'Missing AHU inventory contract')
        value=method.Invoke(component,None)
        row={}
        for key in FIELDS:
            prop=value.GetType().GetProperty(key,FLAGS)
            require(prop is not None,'Missing declaration '+key)
            val=prop.GetValue(value)
            row[key]=None if val is None else str(val)
        result[str(component.InstanceGuid)]=row
    require(bool(result),'No Zone Manager in document')
    return result
os.makedirs(OUT,exist_ok=False)
shutil.copyfile(os.path.join(BASE,'native-checklist.csv'),os.path.join(OUT,'native-checklist.csv'))
receipt={'stage':STAGE,'status':'FAIL','manual_ui':'NOT_TESTED_BY_SCRIPT','ordinary_calculate':'NOT_TESTED_BY_SCRIPT'}
try:
    require(System.Environment.Version.Major>=8,'Use Rhino .NET 8 or later')
    assemblies=[a for a in System.AppDomain.CurrentDomain.GetAssemblies() if str(a.GetName().Name)=='IVANCALC.Eaw.Grasshopper']
    require(len(assemblies)==1,'Expected exactly one loaded EAW assembly')
    asm=assemblies[0]; location=str(asm.Location)
    installed=os.path.join(os.environ['APPDATA'],'Grasshopper','Libraries','IVANCALC.Eaw','IVANCALC.Eaw.gha')
    require(os.path.isfile(location) and os.path.samefile(installed,location),'Loaded noncanonical EAW assembly')
    info=asm.GetCustomAttributes(AssemblyInformationalVersionAttribute,False)
    require(len(info)==1 and str(info[0].InformationalVersion).split('+')[0]==VERSION,'Wrong informational version')
    native=read(installed+'.build-perf.json'); digest=sha(location)
    require(native['stage']==STAGE and native['candidateStatus']=='NATIVE_BUILD_AND_METADATA_PASS','Missing stage-specific build receipt')
    require(native['sha256'].lower()==digest,'Loaded binary differs from build receipt')
    with open(installed+'.sha256',encoding='utf-8-sig') as f:require(f.read().strip().lower()==digest,'Loaded binary differs from installed checksum')
    require(native['sourceSha256'].lower()==sha(os.path.join(BUILD,'source-lock.json')),'Wrong source manifest')
    require(native['rosterSha256'].lower()==sha(os.path.join(BUILD,'component-roster.json')),'Wrong component roster')
    receipt.update(assembly_sha256=digest,source_sha256=native['sourceSha256'],rhino=str(Rhino.RhinoApp.Version),runtime=str(System.Environment.Version),version=VERSION)
    canvas=Grasshopper.Instances.ActiveCanvas
    require(canvas is not None and canvas.Document is not None,'Open the populated test GH project first')
    doc=canvas.Document; before=snapshot(doc)
    write(os.path.join(OUT,'before.json'),before)
    # Require coverage of all five fields in a single multi-AHU manager. An empty
    # project is not a successful AHU persistence qualification.
    populated=[key for key,row in before.items() if all(row[k] and row[k].strip() for k in FIELDS) and len([r for r in row['Ahus'].split(';') if r.strip()])>=2]
    require(bool(populated),'A multi-AHU test manager must contain all five declarations')
    archive=GH_Archive(); require(archive.AppendObject(doc,'Definition'),'GH archive append failed')
    path=os.path.join(OUT,'roundtrip.gh'); require(archive.WriteToFile(path,False,False),'GH archive write failed')
    loaded=GH_Archive();require(loaded.ReadFromFile(path),'GH archive read failed')
    reopened=GH_Document();require(loaded.ExtractObject(reopened,'Definition'),'GH archive extract failed')
    after=snapshot(reopened);write(os.path.join(OUT,'after.json'),after)
    require(before==after,'AHU declarations changed on native archive roundtrip')
    receipt.update(status='PASS_NATIVE_ARCHIVE_ROUNDTRIP',qualified_managers=populated,all_managers=len(before),fields_per_manager=len(FIELDS),gh_sha256=sha(path))
except Exception:
    receipt['exception']=traceback.format_exc()
finally:
    write(os.path.join(OUT,'receipt.json'),receipt)
    print(receipt['status']+' — '+OUT)
    if receipt['status']=='FAIL':print(receipt.get('exception',''))
