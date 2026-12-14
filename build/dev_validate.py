#!/usr/bin/env python3
"""Validate the edited checkout; temporary release locks never need a feature commit."""
import argparse,pathlib,subprocess,sys
ROOT=pathlib.Path(__file__).resolve().parents[1]
p=argparse.ArgumentParser();g=p.add_mutually_exclusive_group();g.add_argument('--quick',action='store_true');g.add_argument('--full',action='store_true');a=p.parse_args()
locks=[ROOT/'PACKAGE_MANIFEST.json',ROOT/'build/native/source-lock.json'];saved=[x.read_bytes() for x in locks]
def run(*argv): subprocess.run([sys.executable,*argv],cwd=ROOT,check=True)
try:
    run('build/git_guard.py');run('build/package.py','--refresh');run('validation/compact/validate.py','--full' if a.full else '--quick');run('build/run_integration_suites.py')
finally:
    for path,b in zip(locks,saved):path.write_bytes(b)
