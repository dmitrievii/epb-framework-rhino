#!/usr/bin/env python3
"""Developer release packaging. Explicit refresh; verification never rewrites inputs."""
import argparse, hashlib, json, pathlib, re, sys, xml.etree.ElementTree as ET, zipfile
ROOT=pathlib.Path(__file__).resolve().parents[1]
MANIFEST='PACKAGE_MANIFEST.json'; LOCK='build/native/source-lock.json'
EXCLUDE_DIRS={'bin','obj','.git','.vs','__pycache__'}
def need(ok,msg):
 if not ok: raise RuntimeError(msg)
def read(n):return json.loads((ROOT/n).read_text(encoding='utf-8-sig'))
def sha(b):return hashlib.sha256(b).hexdigest()
def dump(n,o):(ROOT/n).write_text(json.dumps(o,indent=2)+'\n',encoding='utf-8')
def version():
 p=ET.parse(ROOT/'build/Version.props').getroot().find('PropertyGroup'); suffix=p.findtext('EpbVersionSuffix') or '';v=p.findtext('EpbVersionPrefix')+('-'+suffix if suffix else '');need(re.fullmatch(r'\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?',v),'Invalid semantic version');return v
def paths():
 out=[]
 for p in ROOT.rglob('*'):
  if not p.is_file():continue
  q=p.relative_to(ROOT); n=q.as_posix()
  if q.parts[0].casefold()=='evidence':continue  # local-only vendor/source material
  if q.parts[0] in ('runs','artifacts','dist') or any(x in EXCLUDE_DIRS for x in q.parts) or p.suffix.lower() in ('.user','.suo','.pyc','.pfx','.p12','.key') or p.name in ('.env','.env.local','.DS_Store','Thumbs.db'):continue
  need(not p.is_symlink(),'Symlink in release: '+n);out.append(n)
 need(len(out)==len({n.casefold() for n in out}),'Windows path collision');return sorted(out)
def native_paths(roster):
 return [n for n in roster if n!=LOCK and (n.startswith(('src/','specification/','build/native/','tools/IVANCALC.Eaw.BuildPerfGate/')) or n in ('START.bat','Directory.Build.props','global.json','build/Version.props'))]
def records(names):
 out=[]
 for n in names:
  b=(ROOT/n).read_bytes();out.append({'path':n,'sha256':sha(b),'bytes':len(b)})
 return out
def refresh():
 # Native lock covers the complete source tree, embedded specifications, metadata gate and installer.
 v=version();dump(LOCK,{'format':'EPB-NATIVE-INPUTS-2','productVersion':v,'files':records(native_paths(paths()))})
 dump(MANIFEST,{'format':'EPB-COMPACT-1','productVersion':v,'files':records(n for n in paths() if n!=MANIFEST)})
def verify():
 names=paths();p=read(MANIFEST);l=read(LOCK);v=version()
 need(p['format']=='EPB-COMPACT-1' and l['format']=='EPB-NATIVE-INPUTS-2' and p['productVersion']==l['productVersion']==v,'Release metadata mismatch')
 need(p['files']==records(n for n in names if n!=MANIFEST),'Package manifest mismatch')
 need(l['files']==records(native_paths(names)),'Native lock mismatch')
 return {'status':'PASS_PACKAGE_INTEGRITY','productVersion':v,'entries':len(names),'manifest_verified':len(p['files']),'native_source_lock_verified':len(l['files']),'nativeRhino':'NOT_RUN'}
def main():
 p=argparse.ArgumentParser();p.add_argument('--refresh',action='store_true',help='Developer: regenerate release input locks explicitly');p.add_argument('--pack',type=pathlib.Path,help='Create a verified ZIP outside the source tree');a=p.parse_args()
 if a.refresh:refresh()
 result=verify()
 if a.pack:
  dest=a.pack.resolve();need(not dest.is_relative_to(ROOT),'Archive must be outside release tree');need(not dest.exists(),'Refusing to overwrite archive')
  with zipfile.ZipFile(dest,'x',zipfile.ZIP_DEFLATED,compresslevel=6) as z:
   for n in paths():z.write(ROOT/n,n)
  with zipfile.ZipFile(dest) as z:
   need(z.namelist()==paths(),'ZIP roster mismatch');need(z.testzip() is None,'ZIP CRC failure')
   for row in read(MANIFEST)['files']:need(sha(z.read(row['path']))==row['sha256'],'ZIP input mismatch: '+row['path'])
   need(z.read(MANIFEST)==(ROOT/MANIFEST).read_bytes(),'ZIP manifest mismatch')
  result.update(bytes=dest.stat().st_size,sha256=sha(dest.read_bytes()))
 print(json.dumps(result,indent=2))
if __name__=='__main__':main()
