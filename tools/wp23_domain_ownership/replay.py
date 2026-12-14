#!/usr/bin/env python3
"""Rebuild R1 input and WP23-R2 source domain graph, owner evidence and gates."""
import argparse,subprocess,sys,json,shutil
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('--root',required=True);p.add_argument('--out',required=True);a=p.parse_args()
root=Path(a.root).resolve();out=Path(a.out).resolve();out.mkdir(parents=True,exist_ok=True)
here=Path(__file__).resolve().parent;r1=out/'r1_input'
commands=[
 [sys.executable,str(root/'tools/wp23_quantity/replay.py'),'--root',str(root),'--out',str(r1)],
 [sys.executable,str(here/'reconcile.py'),'--root',str(root),'--r1',str(r1),'--out',str(out)],
 [sys.executable,str(here/'test_reconcile.py'),str(root),str(r1)],
 [sys.executable,str(here/'test_ownership_gate.py')],
 [sys.executable,str(here/'make_viewer.py'),'--out',str(out)],
 ]
for command in commands:
 run=subprocess.run(command,capture_output=True,text=True,cwd=root)
 print('RUN',' '.join(command));print(run.stdout,end='');print(run.stderr,end='',file=sys.stderr)
 if run.returncode:raise SystemExit('WP23_R2_REPLAY_HOLD:'+str(run.returncode))
shutil.copyfile(here/'reference/WP23_R2_QUALIFICATION_MATRIX.csv',out/'WP23_R2_QUALIFICATION_MATRIX.csv')
print('WP23_R2_REPLAY_SOURCE_PASS_RUNTIME_ALL_MODES_HOLD')
