#!/usr/bin/env python3
"""Initialize a verified extracted EPB distribution; no remote action by default."""
import argparse, pathlib, re, subprocess, sys
ROOT = pathlib.Path(__file__).resolve().parents[1]

def git(*args, capture=False, check=True):
    return subprocess.run(['git', *args], cwd=ROOT, text=True, check=check, stdout=subprocess.PIPE if capture else None).stdout

def main():
    p=argparse.ArgumentParser(); p.add_argument('--publish',action='store_true',help='Explicitly push to an existing empty PRIVATE GitHub repository'); a=p.parse_args()
    if (ROOT/'.git').exists():
        raise SystemExit('Existing Git repository found. Use GitHub Desktop or normal Git commands; refusing reinitialization.')
    # Do not accidentally initialize or stage within a parent repository.
    if subprocess.run(['git','rev-parse','--is-inside-work-tree'],cwd=ROOT,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL).returncode==0:
        raise SystemExit('Extract into a directory outside an existing Git repository.')
    subprocess.run([sys.executable,'build/package.py'],cwd=ROOT,check=True)
    subprocess.run([sys.executable,'build/git_guard.py'],cwd=ROOT,check=True)
    remote=None
    if a.publish:
        remote=input('HTTPS URL of your EMPTY PRIVATE GitHub repository: ').strip().rstrip('/')
        if not re.fullmatch(r'https://github\.com/[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+(?:\.git)?',remote):
            raise SystemExit('Use a plain GitHub HTTPS URL; no credentials in URL.')
        if input('Confirm you created it as PRIVATE and reviewed upload rights (type PRIVATE): ')!='PRIVATE':
            raise SystemExit('Publishing cancelled.')
        if git('ls-remote',remote,capture=True).strip():
            raise SystemExit('Remote is not empty. Refusing to overwrite an existing repository.')
    git('init','-b','main');git('config','core.autocrlf','false')
    for key,label in [('user.name','Git author name'),('user.email','Git author email (GitHub noreply address is OK)')]:
        value=(git('config','--get',key,capture=True,check=False) or '').strip()
        if not value:
            value=input(label+': ').strip()
            if not value: raise SystemExit('Set Git identity and then commit manually with GitHub Desktop.')
            git('config','--local',key,value)
    git('add','--all')
    import json
    expected={x['path'] for x in json.loads((ROOT/'PACKAGE_MANIFEST.json').read_text())['files']}|{'PACKAGE_MANIFEST.json'}
    actual=set((git('ls-files','-z',capture=True) or '').split('\0'))-{''}
    if actual!=expected:
        raise SystemExit('Git roster differs from verified release: missing='+str(sorted(expected-actual)[:10])+' extra='+str(sorted(actual-expected)[:10]))
    git('commit','-m','Import EPB Rhino alpha.45 source-graph partial baseline and engineering workflow')
    git('tag','epb-alpha45-source-graph')
    if remote:
        git('remote','add','origin',remote);git('push','-u','origin','main');git('push','origin','epb-alpha45-source-graph')
    print('Baseline commit:',git('rev-parse','HEAD',capture=True).strip())
    print('Ready. Read GITHUB_SETUP.md for integration branch, Actions and worker tasks.')
if __name__=='__main__':main()
