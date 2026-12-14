#!/usr/bin/env python3
"""Read licensed source PDFs locally; report comparisons, not source documents or fitted inputs."""
import argparse,csv,hashlib,json,re,subprocess,collections,math
from pathlib import Path
from decimal import Decimal
p=argparse.ArgumentParser();p.add_argument('norms',type=Path);p.add_argument('runs',type=Path);p.add_argument('out',type=Path);a=p.parse_args();a.out.mkdir(parents=True,exist_ok=True)
root=Path(__file__).resolve().parents[1]; oracle=root/'validation/AT2025_IMMUTABLE_ORACLE'
def read(stem):
 f=a.norms/(stem+'.pdf');t=subprocess.check_output(['pdftotext','-layout',str(f),'-'],text=True);return hashlib.sha256(f.read_bytes()).hexdigest(),'\n'.join(l.lstrip() for l in t.splitlines())
def tables(t):
 s=re.split(r'^Tabelle (\d+) [—–] ',t,flags=re.M);return {int(s[i]):s[i+1] for i in range(1,len(s),2)}
num=r'(?<!\d)[−–-]?(?:\d{1,3}(?:[ \xa0]\d{3})+|\d+),\d{2,3}(?!\d)'
def nums(s):return [Decimal(x.replace(' ','').replace('\xa0','').replace(',','.').replace('−','-').replace('–','-')) for x in re.findall(num,s)]
def dec(x):return Decimal(str(x)) if x is not None else None
def save(n,r):
 with (a.out/n).open('w',newline='',encoding='utf-8') as f:
  w=csv.DictWriter(f,fieldnames=list(r[0]));w.writeheader();w.writerows(r)
def comp(rows,doc,table,field,expected,actual):rows.append(dict(document=doc,table=table,field=field,oracle=expected,source=actual,status='PASS' if expected==actual else 'DIFFERENT'))
hashes={}; rows=[]; h56=json.loads((oracle/'H5056_2_2025/oracle.json').read_text());h50=json.loads((oracle/'H5050_2_2025/oracle.json').read_text());
stem='OENORM_H_5056-2_2025_10_15_de'; hashes[stem],t=read(stem);assert hashes[stem]==h56['sourcePdfSha256'];b=tables(t)
for tab in h56['resultTables']:
 n=tab['tableNumber']
 for r in tab['vectors']:
  v=nums(re.search(r'^'+str(r['fall'])+r'\s+([^\n]+)',b[n],re.M)[1]); exp=r['monthlyHEBKWh']+[r['annualSpecificHEBKWhM2a']];assert len(v)==len(exp)==13,(n,r['fall'],v)
  for i,(x,y) in enumerate(zip(exp,v)):comp(rows,stem,n,f'Fall {r["fall"]}, '+(str(i+1) if i<12 else 'annual'),dec(x),y)
# Service rows use printed column order and expected number of cells; certificates use printed labels, not value search.
missing=[]
for edition in ('2025_10_15','2026_11_01'):
 stem='OENORM_H_5050-2_'+edition+'_de';hashes[stem],t=read(stem);b=tables(t)
 if edition.startswith('2025'):assert hashes[stem]==h50['sourcePdfSha256']
 for rs in h50['resultSets']:
  for cl in ('reference','site'):
   tab=rs['tables'][cl];n=tab['tableNumber'];cc=tab['columns'];v=[nums(l) for l in b[n].splitlines()];v=[x for x in v if len(x)==len(cc)];assert len(v)==4,(n,v)
   for (k,rr),vv in zip(tab['rows'].items(),v):
    for c,y in zip(cc,vv):comp(rows,stem,n,k+' '+c,dec(rr[c]),y)
  tab=rs['tables']['certificate'];n=tab['tableNumber'];block=b[n]
  # Match numeric value immediately after exact printed label; special line wraps handled separately.
  for m in tab['metrics']:
   q=m['quantity'];pat=r'(?<![\w,])'+re.escape(q)+r'\s+('+num+r'|[–−-]+(?=\s|$))';hits=re.findall(pat,block)
   if q=='KWKExport,SK':hits=re.findall(r'EEBSK\s+'+num+r'\s+kWh/\(m2\s*·\s*a\)\s+('+num+r')',block)
   if not hits or len(hits)!=1:
    missing.append(dict(document=stem,table=n,field=q,oracle=m['value'],reason='missing or ambiguous printed label',hits=str(hits)));continue
   y=nums(hits[0]);y=y[0] if y else None;comp(rows,stem,n,q,dec(m['value']),y)
save('source-cells.csv',rows)
if missing:save('source-unparsed.csv',missing)
else:(a.out/'source-unparsed.csv').unlink(missing_ok=True)
# Rebuild the union without selecting a numerical best-fit for production.
by=collections.defaultdict(list)
for f in sorted(a.runs.glob('*/H5056_2_FINAL_RECERTIFICATION_113.csv')):
 for r in csv.DictReader(f.open()):by[r['id']].append((f.parent.name,r))
ledger=[]
for k,v in sorted(by.items(),key=lambda x:(int(x[1][0][1]['table']),int(x[1][0][1]['fall']))):
 executable=[(m,r) for m,r in v if r['actual_annual_specific']];matches=[m for m,r in executable if r['monthly_pass']=='True' and abs(float(r['annual_delta']))<=.00501];mode,r=executable[0] if executable else v[0]
 n=int(r['table']);mx=r['semantic_case']=='MAX_REFERENCE';group=('maximum-reference equipment and thermal/auxiliary boundary' if mx else 'tertiary / shared-pipe DHW and circulation' if n in (25,30,36) else 'gas absorption HP' if n in (32,38) else 'groundwater HP' if n==46 else 'solar thermal / woodchip' if n==50 else 'bivalent HP / log boiler' if n==48 else 'fuel cell / CHP' if n==59 else 'other')
 ledger.append(dict(id=k,table=n,family=r['family'],semantic_case=r['semantic_case'],status='MATCH' if matches else 'RESIDUAL' if executable else 'BLOCKED',group=group,executed_modes=';'.join(m for m,r in executable),matching_modes=';'.join(matches),illustrative_mode=mode,illustrative_annual_delta=r['annual_delta'],illustrative_monthly_max_delta_kwh=r['monthly_max_delta_kwh'],source_findings=r['source_open_findings']))
save('residual-ledger.csv',ledger)
# Source-exact focused equation and equipment checks. These are textual presence guards; visual verification is separate.
checks=[]
def check(doc,name,test):checks.append(dict(document=doc,check=name,status='PASS' if test else 'FAIL'))
for ed in ('2019_01_15','2024_03_01','2025_10_15'):
 stem='OENORM_H_5056-1_'+ed+'_de';hashes[stem],t=read(stem)
 check(stem,'fuel-cell row has missing C/D and G=36.4',bool(re.search(r'^Brennstoffzelle\s+80,0\s+1,5\s+[–-]\s+[–-][^\n]*36,4',t,re.M)))
 if ed.startswith('2025'):
  check(stem,'Table 18 hydrogen HHV/LHV factor 1.18',bool(re.search(r'^Wasserstoff\s+1,18',t,re.M)))
  check(stem,'§12.6 proportional PV allocation', 'verteilen ist.' in t.split('12.6 Ermittlung des Endenergiebedarfs in beiden Nachweiswegen')[-1].split('12.7 Photovoltaikexport')[0])
  check(stem,'Eq 221/222 export factor 0.8',len(re.findall(r'0,8\s*⋅\s*∑',t))>=2)
  check(stem,'Eq 293 bivalent calendar runtime', 'für bivalente\nAnlagen gemäß Gleichung (293)' in t)
  check(stem,'Eq 311–316 monthly aggregate electrical balance',all(f'({i})' in t for i in range(311,317)))
stem='OENORM_H_5056-2_2025_10_15_de';_,t=read(stem);b=tables(t)
check(stem,'T53 explicitly gives 5.00 + 1.44 = 6.44 kW',bool(re.search(r'6,44 kW \(= 5,00 kW \+ 1,44 kW\)',b[53])))
check(stem,'T58 combined regulation modulating',bool(re.search(r'Leistungsregelung\s+modulierend',b[58])))
stem='OENORM_H_5050-1_2025_10_15_de';hashes[stem],t=read(stem);check(stem,'§7.6 EEB equations 78 and 81',all(f'({i})' in t for i in (78,81)))
# Conditional fuel-cell feasibility: Eq285 heat-side allocation versus physical fuel.
# Published values enter inverse feasibility only; no forward solver parameter is inferred.
rs=h50['resultSets'][-1]['tables']; cert={x['quantity']:x['value'] for x in rs['certificate']['metrics']};
area=192.; P=1.2; G=.364; eta=(80+1.5*math.log10(P))/100; ratio=G/(1-G); hhv_lhv=1.18
h2=rs['site']['rows']['PEB_total']['HEB']*area
pub=cert['KWKExport,SK']*area; hh=cert['HHSB']*area
max_yield=P*ratio*8760; max_surplus=max_yield-hh
# Eq1 household demand is proportional to calendar days; each monthly maximum exceeds the household load.
assert max_yield>hh
# Maximum possible surplus under these premises, neglecting all auxiliary demand.
# Also report the existing inverse constraint and alternative accounting boundary.
heat_side=h2*eta/hhv_lhv*ratio; required_heat=pub/ratio; required_normative=required_heat*hhv_lhv/eta
chp=dict(assumptions='192 m2, 1.2 kW, 365 days, fixed Table68 G, H5050 HEB column conditionally hydrogen-related, HHV/LHV 1.18. Eq285 nonmodulating zero standby only for heat-side alternative. No calibration or normative admission.',
  table131_hydrogen_related_energy_kwh=h2,table132_export_label_kwh=pub,
  annual_gross_nameplate_upper_kwh=max_yield,household_annual_kwh=hh,annual_export_upper_household_only_kwh=max_surplus,
  minimum_export_excess_with_rounding_kwh=(cert['KWKExport,SK']-.005)*area-(max_yield-(cert['HHSB']-.005)*area),
  gross_if_h2_is_physical_lhv_input_kwh=h2*eta*G,gross_if_h2_is_physical_hhv_input_kwh=h2*eta*G/hhv_lhv,
  gross_if_h2_is_eq285_heat_side_zero_standby_kwh=heat_side,conditional_difference_kwh=heat_side-pub,
  inferred_heat_if_label_is_gross_kwh=required_heat,conditional_full_load_hours=required_heat/P,
  conditional_heat_side_required_kwh=required_normative,conditional_unexplained_heat_side_kwh=h2-required_normative,
  eeb_sk_identity_residual=cert['EEBSK']-cert['HEBSK']-cert['HHSB'])
(a.out/'chp-boundary.json').write_text(json.dumps(chp,indent=2))
stem='OENORM_H_5050-2_2026_11_01_de';_,t=read(stem);check(stem,'§4.2.1 defines KWKProd,SK',bool(re.search(r'^KWKProd,SK\s+spezifische Stromproduktion',t,re.M)))
check(stem,'T132 has split KWKExport,SK label',bool(re.search(r'KWKEx-[\s\S]{0,500}port,SK',tables(t)[132])))
save('focused-source-checks.csv',checks)
summary=dict(source_hashes=hashes,comparisons=dict(collections.Counter((r['document']+' '+r['status']) for r in rows)),source_differences=[r for r in rows if r['status']!='PASS'],unparsed=len(missing),union=dict(collections.Counter(r['status'] for r in ledger)),residual_groups=dict(collections.Counter(r['group'] for r in ledger if r['status']=='RESIDUAL')),focused_checks=dict(collections.Counter(r['status'] for r in checks)),strict_admission='HOLD')
(a.out/'summary.json').write_text(json.dumps(summary,indent=2,default=str));print(json.dumps(summary,indent=2,default=str))
