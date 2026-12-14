#!/usr/bin/env python3
"""Single command to rebuild the physical dictionary and source/temporal test evidence."""
import argparse,subprocess,sys
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('--root',default=str(Path(__file__).resolve().parents[2]));p.add_argument('--out',default='');a=p.parse_args()
root=Path(a.root).resolve();out=Path(a.out).resolve() if a.out else root/'WP23_R1_RESULTS';out.mkdir(parents=True,exist_ok=True)
here=Path(__file__).resolve().parent
cmds=[
 [sys.executable,str(here/'reconcile.py'),'--root',str(root),'--out',str(out)],
 [sys.executable,str(here/'triage_public_api.py'),'--root',str(root),'--out',str(out)],
 [sys.executable,str(here/'validate.py'),'--root',str(root),'--out',str(out)],
 [sys.executable,str(here/'test_reconciliation.py'),str(root),str(out)],
 [sys.executable,str(here/'make_viewer.py'),'--out',str(out)],
 [sys.executable,str(root/'tools/wp23_freeze/verify_source_files.py'),str(root),str(here/'reference/WP23_R0_SOURCE_SHA256.csv')]
]
for c in cmds:
 r=subprocess.run(c,text=True,capture_output=True,cwd=str(root));print('COMMAND', ' '.join(c));print(r.stdout,end='');print(r.stderr,end='',file=sys.stderr)
 if r.returncode:print('WP23_R1_REPLAY_BLOCK',r.returncode);sys.exit(r.returncode)
print('WP23_R1_REPLAY_PASS')
