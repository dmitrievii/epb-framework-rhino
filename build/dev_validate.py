#!/usr/bin/env python3
"""Validate edited checkout, retaining independent evidence on failure."""
import argparse,pathlib,subprocess,sys,tempfile
ROOT=pathlib.Path(__file__).resolve().parents[1]
p=argparse.ArgumentParser();g=p.add_mutually_exclusive_group();g.add_argument('--quick',action='store_true');g.add_argument('--full',action='store_true');a=p.parse_args()
locks=[ROOT/'PACKAGE_MANIFEST.json',ROOT/'build/native/source-lock.json'];saved=[x.read_bytes() for x in locks]
def run(*argv,check=True): return subprocess.run([sys.executable,*map(str,argv)],cwd=ROOT,check=check).returncode
try:
    run('build/git_guard.py');run('build/package.py','--refresh')
    run('validation/compact/test_campaign_control.py')
    with tempfile.TemporaryDirectory(prefix='epb-qualification-') as tmp:
        marker=pathlib.Path(tmp)/'managed-build.ok'
        managed=run('validation/compact/validate.py','--full' if a.full else '--quick','--managed-build-marker',marker,check=False)
        if marker.is_file() and marker.read_text().strip()=='PASS_MANAGED_BUILD':
            integration=run('build/run_integration_suites.py',check=False)
        else:
            print('BLOCKED integration suites: no successful managed build in this campaign',flush=True)
            integration=1
        if managed or integration:sys.exit(1)
finally:
    for path,b in zip(locks,saved):path.write_bytes(b)
