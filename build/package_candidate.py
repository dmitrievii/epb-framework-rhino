#!/usr/bin/env python3
"""Package the current fully tested managed CI checkout, including compact run evidence.
The candidate remains explicitly not native-qualified or newly statutory-admitted.
Run in disposable CI checkout after one full validation and registered integration suites.
"""
import hashlib,json,pathlib,shutil,subprocess,sys
ROOT=pathlib.Path(__file__).resolve().parents[1]
def need(c,m):
 if not c:raise RuntimeError(m)
def newest(kind):
 rows=sorted((ROOT/'runs'/kind).glob('*/SUMMARY.json'));need(bool(rows),'Missing '+kind+' summary');return rows[-1]
def read(p):return json.loads(p.read_text(encoding='utf-8-sig'))
if __name__=='__main__':
 need(len(sys.argv)==2,'Usage: package_candidate.py <new-external-zip>')
 # Check exact tested input tree, before adding generated qualification reports.
 subprocess.run([sys.executable,'build/git_guard.py'],cwd=ROOT,check=True,stdout=sys.stderr)
 subprocess.run([sys.executable,'build/package.py'],cwd=ROOT,check=True,stdout=sys.stderr)
 m=newest('validation');n=newest('integration');mr=read(m);nr=read(n);raw=(ROOT/'PACKAGE_MANIFEST.json').read_bytes()
 need(mr['status']=='PASS_MANAGED' and mr['scope']=='full','Full managed validation required')
 need(mr['stages']['package_integrity']['manifestSha256']==hashlib.sha256(raw).hexdigest(),'Qualification was not executed on this package manifest')
 need(nr['status'] in ('PASS_EXECUTABLE_SUITES','NO_NEW_SUITES_IMPLEMENTED'),'Additional integration suite run failed')
 sha=subprocess.check_output(['git','rev-parse','HEAD'],cwd=ROOT,text=True).strip()
 dest=ROOT/'validation/compact/qualification/ci'/sha;need(not dest.exists(),'Candidate evidence already exists')
 dest.mkdir(parents=True)
 (dest/'QUALIFIED_INPUT_MANIFEST.json').write_bytes(raw)
 for p,kind in [(m,'managed'),(n,'integration')]:
  shutil.copyfile(p,dest/(kind+'-SUMMARY.json'));shutil.copyfile(p.parent/'EVIDENCE.zip',dest/(kind+'-EVIDENCE.zip'))
 (dest/'CANDIDATE_STATUS.json').write_text(json.dumps({'commit':sha,'managed':'PASS','newIntegrationSuites':nr['status'],'nativeRhino':'NOT_RUN','newStatutoryMultiAhuAdmission':'NOT_ESTABLISHED_BY_PACKAGER'},indent=2)+'\n')
 subprocess.run([sys.executable,'build/package.py','--refresh'],cwd=ROOT,check=True,stdout=sys.stderr)
 subprocess.run([sys.executable,'build/package.py','--pack',sys.argv[1]],cwd=ROOT,check=True)
