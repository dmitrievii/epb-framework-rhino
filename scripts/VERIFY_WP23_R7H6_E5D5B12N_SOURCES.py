#!/usr/bin/env python3
"""Verify selected immutable oracle entries against the user's original PDFs.
Requires pdftotext; reports counts and document hashes, not reproduced source tables.
"""
import argparse,csv,hashlib,json,re,subprocess
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
PAT=r'(?<!\d)(?:\d{1,3}(?:[ \xa0]\d{3})+|\d+),\d{2}(?!\d)'
def nums(s):return [float(v.replace(' ','').replace('\xa0','').replace(',','.')) for v in re.findall(PAT,s)]
def blocks(p):
    s=subprocess.check_output(['pdftotext','-layout',str(p),'-'],text=True)
    t=re.split(r'^Tabelle (\d+) [—–] ','\n'.join(x.lstrip(' ') for x in s.splitlines()),flags=re.M)
    return {int(t[i]):t[i+1] for i in range(1,len(t),2)}
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def main():
    a=argparse.ArgumentParser();a.add_argument('norms',type=Path);a.add_argument('out',type=Path);a.add_argument('--root',type=Path,default=ROOT);args=a.parse_args()
    root=args.root/'validation/AT2025_IMMUTABLE_ORACLE';p=args.norms/'OENORM_H_5058-2_2025_10_15_de.pdf'; d=json.loads((root/'H5058_2_2025/oracle.json').read_text(encoding='utf-8-sig'));assert sha(p)==d['sourcePdfSha256']; b=blocks(p);rows=[]
    for t in d['resultTables']:
        if t['variant'] not in (1,2,3):continue
        n=t['tableNumber'];count=0
        for m,row in list(t['monthly'].items())+[('Summe',t['sum'])]:
            line=re.search(r'^'+re.escape(m)+r'\s+([^\n]+)',b[n],re.M); assert line,(n,m);v=nums(line[1]);assert len(v)==7,(n,m,v)
            for k,x in zip(t['columns'],v):assert row[k]==x,(n,m,k,row[k],x);count+=1
        rows.append(dict(document=p.name,sha256=sha(p),table=n,cells=count,status='PASS'))
    assert sum(x['cells'] for x in rows)==1092
    p=args.norms/'OENORM_H_5050-2_2026_11_01_de.pdf';b=blocks(p);d=json.loads((root/'H5050_2_2025/oracle.json').read_text(encoding='utf-8-sig'))
    for r in d['resultSets']:
        if r['combination'] not in ('40','41','42'):continue
        for c in ('reference','site'):
            t=r['tables'][c];n=t['tableNumber'];v=[nums(line) for line in b[n].splitlines()];v=[x for x in v if len(x)==10];assert len(v)==4,(n,v)
            for k,x in zip(('PEB_total','PEB_nonrenewable','PEB_renewable','CO2eq'),v):assert t['rows'][k]['KEB']==x[-2],(n,k,x)
            rows.append(dict(document=p.name,sha256=sha(p),table=n,cells=4,status='PASS'))
    assert sum(x['cells'] for x in rows)==1116
    args.out.mkdir(parents=True,exist_ok=True)
    with (args.out/'B12N_SOURCE_VERIFICATION.csv').open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=rows[0]);w.writeheader();w.writerows(rows)
    print('PASS: 1092 H5058-2 and 24 H5050-2 cooling-indicator cells verified')
if __name__=='__main__':main()
