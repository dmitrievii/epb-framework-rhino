"""Preserve all source bytes and normalize XML with lossless identity, no solver admission."""
import csv, json, hashlib, shutil, sys, re
from pathlib import Path
from collections import Counter, defaultdict
from decimal import Decimal, InvalidOperation
import xml.etree.ElementTree as ET
from bs4 import BeautifulSoup
src,out=map(Path,sys.argv[1:3]); out.mkdir(parents=True,exist_ok=True)
def write(path,rows):
 path.parent.mkdir(parents=True,exist_ok=True)
 with path.open('w',encoding='utf-8',newline='') as f:
  w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
manifest=[]; summaries=[]; allrows=[]; htmlrows=[]
for i,edition in enumerate(['2025','2024','2019','2015','2010','2008'],1):
 suffix='' if i==1 else f'_{i}'
 xp=src/f'EAWAT_Validierung{suffix}.xml'; root=ET.parse(xp).getroot(); date=root.findtext('header/created-Date-Time'); vendor=root.findtext('header/vendor'); cols=root.findall('collection'); assert len(set(c.get('id') for c in cols))==len(cols)
 prefix=f'APH_26.0.043_{edition}_{date[11:19].replace(":", "")}Z'; folder=out/'01_ArchiPHYSIK'/edition; folder.mkdir(parents=True,exist_ok=True)
 for ext in ['xml','html','csv']:
  p=src/f'EAWAT_Validierung{suffix}.{ext}'; dest=folder/f'{prefix}.{ext}'; shutil.copyfile(p,dest); assert sha(p)==sha(dest)
  manifest.append(dict(edition=edition,run_timestamp_utc=date,vendor=vendor,original=p.name,path=str(dest.relative_to(out)),sha256=sha(dest),bytes=dest.stat().st_size,association='XML/HTML internal timestamp' if ext!='csv' else 'Upload order only; headerless, edition unverified'))
 s=BeautifulSoup((folder/f'{prefix}.html').read_bytes(),'html.parser'); assert date in s.get_text(); tables=[t for t in s.find_all('table') if t.has_attr('coll-data') or t.has_attr('coll-id-data')]; tids={t.get('coll-data',t.get('coll-id-data')) for t in tables}; assert tids=={c.get('id') for c in cols}
 rows=[]; kinds=Counter(); context_count=0
 for c in cols:
  cid=c.get('id'); occurrence=Counter()
  for ctx in c.findall('context'):
   name=ctx.get('name',''); project=ctx.get('projectName',''); occurrence[name,project]+=1; ctxno=occurrence[name,project]; context_count+=1; qcounter=Counter()
   for e in ctx:
    if list(e): leaves=list(e)
    else: leaves=[e]
    for index,l in enumerate(leaves,1):
     field=l.get('name',''); value=l.get('val',l.text or '').strip(); qcounter[e.tag,l.tag,field]+=1
     keyidx=qcounter[e.tag,l.tag,field]; period=str(index) if e.tag in ('monthly','hourly') else ''
     try: numeric=Decimal(value).is_finite()
     except InvalidOperation:numeric=False
     rows.append(dict(edition=edition,run_timestamp_utc=date,collection=cid,context=name,project=project,context_occurrence=ctxno,element=e.tag,leaf=l.tag,field=field,field_occurrence=keyidx,period_index=period,value=value,numeric=int(numeric),source_kind='vendor_executed_report'))
     kinds[e.tag]+=1
 for t in tables:
  for rowidx,tr in enumerate(t.find_all('tr')):
   for colidx,td in enumerate(tr.find_all('td',recursive=False)):
    title=td.get('title','').strip(); m=re.fullmatch(r'soll:\s*(.*?)\s*',title,re.S)
    if m:
     actual=td.get_text(strip=True); expected=m.group(1).strip(); cls=' '.join(td.get('class',[]));
     htmlrows.append(dict(edition=edition,collection=t.get('coll-data',t.get('coll-id-data')),row=rowidx,column=colidx,context=tr.find('td').get_text(strip=True),actual=actual,vendor_expected=expected,vendor_class=cls))
 write(folder/'normalized-results.csv',rows); allrows.extend(rows)
 summaries.append(dict(edition=edition,timestamp=date,collections=len(cols),contexts=context_count,scalar_records=len(rows),numeric_records=sum(int(r['numeric']) for r in rows),html_small=len(s.select('td.fail')),html_large=len(s.select('td.fail_large')),html_tables=len(tables)))
write(out/'manifest.csv',manifest);write(out/'03_Comparison'/'campaign-summary.csv',summaries);write(out/'03_Comparison'/'all-normalized-results.csv',allrows);write(out/'03_Comparison'/'vendor-html-comparison.csv',htmlrows);print(json.dumps(summaries,indent=2))
