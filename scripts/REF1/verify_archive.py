"""Validate byte provenance and content reconciliation, and index standard-specific files."""
import csv,sys,json,hashlib,collections,re
from pathlib import Path
from decimal import Decimal,InvalidOperation
p=Path(sys.argv[1]); comp=p/'03_Comparison'; read=lambda f:list(csv.DictReader(f.open(encoding='utf-8')))
def write(f,rows):
 f.parent.mkdir(parents=True,exist_ok=True)
 with f.open('w',encoding='utf-8',newline='') as h:w=csv.DictWriter(h,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def norm(v):
 try:return str(Decimal(v).normalize())
 except InvalidOperation:return v.strip()
manifest=read(p/'manifest.csv');assert len(manifest)==18
for r in manifest:assert hashlib.sha256((p/r['path']).read_bytes()).hexdigest()==r['sha256']
a=read(comp/'all-normalized-results.csv');b=read(comp/'vendor-html-comparison.csv');assert len(a)==len(b)
assert collections.Counter((r['edition'],r['collection'],norm(r['value'])) for r in a)==collections.Counter((r['edition'],r['collection'],norm(r['actual'])) for r in b)
keys=['edition','run_timestamp_utc','collection','context','project','context_occurrence','element','leaf','field','field_occurrence','period_index'];assert len({tuple(r[k] for k in keys) for r in a})==len(a)
by=collections.defaultdict(list)
for r in a:
 c=r['collection'];m=re.match(r'ON_([BH])_(\d+)',c); std=(m[1]+m[2]) if m else 'OTHER';by[r['edition'],std].append(r)
for (year,std),rows in sorted(by.items()):write(p/'01_ArchiPHYSIK'/year/'By_Standard'/f'{std}_{year}_results.csv',rows)
compare=read(comp/'oracle-comparison.csv')+read(comp/'additional-source-comparison.csv');stats=collections.defaultdict(collections.Counter)
for r in compare:stats[r['standard']][r['status']]+=1
summary={'raw_files_preserved':len(manifest),'scalar_records':len(a),'numeric_records':sum(int(r['numeric']) for r in a),'distinct_observation_keys':len(a),'html_xml_value_multiset_agreement':len(a),'mapped_oracle_cells':len(compare),'comparison_by_standard':{k:dict(v) for k,v in stats.items()},'comparison_total':dict(collections.Counter(r['status'] for r in compare)),'vendor_html_classes':dict(collections.Counter(r['vendor_class'] or 'unflagged' for r in b)),'production_admission':'HOLD'}
(p/'REF1-summary.json').write_text(json.dumps(summary,indent=2));print(json.dumps(summary,indent=2))
