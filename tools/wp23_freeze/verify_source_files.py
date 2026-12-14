#!/usr/bin/env python3
"""Strict hash gate. Checks pre-refactor source baseline, not a rename compatibility test."""
import csv,hashlib,sys
from pathlib import Path
if len(sys.argv)!=3:
 print('verify_source_files.py <root> <WP23_R0_SOURCE_SHA256.csv>',file=sys.stderr);sys.exit(2)
root=Path(sys.argv[1]);table=Path(sys.argv[2]);diff=[];count=0
with table.open(newline='',encoding='utf-8') as f:
 for row in csv.DictReader(f):
  count+=1;path=root/row['path']
  actual=hashlib.sha256(path.read_bytes()).hexdigest() if path.is_file() else 'MISSING'
  if actual!=row['sha256']:diff.append((row['path'],actual))
print(f'STRICT_SOURCE_SHA256: {count-len(diff)}/{count} PASS')
for p,actual in diff[:40]:print('DRIFT',p,actual)
sys.exit(0 if not diff else 1)
